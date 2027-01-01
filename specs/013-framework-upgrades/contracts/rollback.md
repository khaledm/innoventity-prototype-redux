# Contract: Rollback

Covers FR-013 and SC-005: users are back on the previous version within 30 minutes of the decision, with no data lost. Nothing here uses the Deploy workflows or needs the release approval.

| Step | Method |
|---|---|
| 1. Hosting tools | [Restore the Terraform state](#hosting-tools) |
| 2. Runtime | [Swap](#api-and-runtime-swap) with expected runtime `DOTNETCORE\|8.0` |
| 3. API | [Swap](#api-and-runtime-swap) with expected runtime `DOTNETCORE\|10.0` |
| 4. Website | [Publish the previous build](#website) |

**Who**: the maintainer, signed in with `az login` and `gh auth login`. The swap is a production change, so the script always asks before it makes it.

## API and runtime: swap

**Script**: `infrastructure/scripts/rollback-api.ps1`

| Parameter | Meaning |
|---|---|
| `-ExpectedStack` | Required. Runtime of the version being restored |
| `-FromRunId` | Optional. Deploy this run's build to staging first, when staging no longer holds the previous version |
| `-WhatIf` | Run every check and change nothing |

**It must do these in order, and stop at the first failure:**

1. Confirm the subscription, the app and both slots.
2. List Deploy runs that are queued, running or waiting. Cancel them after confirmation. Without this, approving an old run later would swap the slots again and put the faulty version back.
3. Confirm that staging holds the previous version: its last deployment is **older** than the last swap. If it is newer, stop and ask for `-FromRunId`.
4. Confirm that staging's runtime equals `-ExpectedStack`.
5. Wait up to 2 minutes for staging's `/health` to report `Healthy`.
6. Show both versions and ask for confirmation.
7. Swap: `az webapp deployment slot swap --slot staging --target-slot production`.
8. Confirm that production now has the deployment that staging had, the expected runtime and a healthy `/health`.

| Exit code | Meaning |
|---|---|
| 0 | Rolled back and verified, or `-WhatIf` passed every check |
| 1 | Stopped before the swap; production is unchanged |
| 2 | Swapped, but the checks afterwards failed; act now |

**With `-FromRunId`**, step 3 is replaced by: download `api-package-<run id>`, deploy it to staging and continue from step 4. If the runtime is wrong, the script stops, because changing it is a separate decision. No migration runs, so the database firewall is not involved.

**Running it twice** would bring the faulty version back, because staging then holds it. Step 6 shows which version is about to go live for this reason.

**Afterwards, the same day:**

- Revert the change on `Main`. Otherwise the next API merge releases it again.
- For step 2, set the two runtime values in Terraform to match the slots, and check that the plan shows no change. Otherwise the next infrastructure run moves production forward again.
- Record it in `release-log.md`.

## Website

**Script**: `infrastructure/scripts/rollback-website.ps1 -FromRunId <run id>`

1. Cancel Deploy Frontend runs that are queued, running or waiting, after confirmation.
2. Download `frontend-build` from the run and check that it contains `index.html` and `staticwebapp.config.json`. The second file carries the security headers.
3. Read the deployment token from Azure into an environment variable for this process only. Never print or save it.
4. Ask for confirmation, then publish with `swa deploy --env production`, using a fixed version of the tool.
5. Run `DeploymentValidation.Tests.ps1` against the live address.

Exit codes are the same as above. Afterwards, revert the change on `Main`.

## Hosting tools

No user traffic depends on the provider version, so users notice nothing during this rollback.

1. Stop: make no other infrastructure change, and cancel Infrastructure runs in progress.
2. Restore the state version saved just before the change (Terraform 1.17 or the provider), for `data` and then `core`.
3. From a checkout of the previous commit, and with the Terraform version it used, run `terraform plan` for both. They must show no change.
4. Only then revert on `Main`. `infra.yml` applies as soon as the revert lands.

If a plan shows a deletion or replacement, do not apply it.

## Rehearsal

Each method is rehearsed before the step it protects, timed, and recorded in `release-log.md`.

| Method | Rehearsal |
|---|---|
| Swap | `-WhatIf`, then one real swap and a swap back while both slots hold the same code. Production is swapped twice, so it needs approval |
| `-FromRunId` | Deploy a kept build to staging, without the swap |
| Website | Publish the build that is already live. Needs approval |
| State | Restore into a separate container and run `terraform plan` from there |
