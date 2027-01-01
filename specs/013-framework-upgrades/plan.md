# Implementation Plan: Supported Platform Upgrade

**Branch**: `013-framework-upgrades` | **Date**: 2027-01-01 | **Spec**: [spec.md](./spec.md)

## Summary

Move the API to .NET 10, the website to Angular 22 and the hosting definition to Azure provider 4.x, with no change that users notice. Trials have shown that both upgrades build and pass their tests ([trial-findings.md](./trial-findings.md)), so this plan is mostly about releasing them safely.

The work is six steps, each released and undone on its own. Step 0 comes first because rollback does not work reliably today: a website change overwrites the slot that holds the previous API, and a waiting Deploy run can undo a rollback. It also replaces the 24-hour timer: from then on, nothing goes live until the maintainer approves it. Rollback is a direct slot swap run by the maintainer, outside the Deploy workflow.

## Technical Context

**Language/Version**: C# on .NET 8 → 10; TypeScript 5.7 → 6.0 on Angular 19 → 22; Node 20/22 → 24; Terraform 1.6 → 1.17

**Primary Dependencies**: EF Core 8 → 10.0.16, JwtBearer 8 → 10.0.16, Swashbuckle 6.5 → 10.3.1, Angular Material 19 → 22, Azure provider 3.117 → 4.81.0. Full list: [research.md](./research.md#r12-packages)

**Storage**: Azure SQL (Basic) through EF Core. No schema change

**Testing**: xUnit, Jest, Playwright, Stryker.NET, Pester, Terratest

**Target Platform**: Azure App Service on Linux with a staging slot; Azure Static Web Apps (Free)

**Project Type**: Web application (API and single-page website) with infrastructure as code

**Performance Goals**: 95% of sampled API requests within 200 ms, or no more than 10% slower than before (SC-010); first visit downloads no more than 10% more (SC-006)

**Constraints**: No planned downtime; rollback within 30 minutes; no API, data or access change; every production release needs the maintainer's approval; changing the database firewall is out of scope

**Scale/Scope**: 18 files using `WithOpenApi`, about 23 test files, 10 website templates, 8 workflows. About 110 real API requests in the last 14 days

## Constitution Check

*Checked before research and again after design.*

| Principle | Result | Notes |
|---|---|---|
| 1. User experience first | Pass | No intended change; differences are reviewed in five browsers |
| 2. Quality is non-negotiable | **Exception** | API speed is not tested before release, and four bid files are exempt from the 80% score. See Complexity Tracking |
| 3. Simplicity | Pass | Uses slots and tools already in place; two small scripts added |
| 4. Specification drives implementation | Pass | Spec clarified before planning |
| 5. Tests must prove they work | Pass | Existing tests kept. Pipeline and rollback checks are shown to stop a bad case before they are trusted |
| 6. Humans decide | Pass | The owner reviews sign-in package changes, hosting plans and each release |
| 7. Architecture supports evolution | Pass | No structural change |
| 8. Commit messages | Pass | One commit per major version or concern |

**Result after design**: no new violations. The two exceptions are the owner's decisions from the 2027-01-01 clarifications.

## Release Steps

Each step starts only when the one before it has passed its production checks. Checks are in [quickstart.md](./quickstart.md).

### Step 0: release safety

No platform version changes.

1. `deploy.yml`: ignore website-only changes, and let a newer run cancel an older one ([R2](./research.md#r2-two-pipeline-faults-that-would-break-rollback)).
2. Add `rollback-api.ps1` and `rollback-website.ps1`, following [rollback.md](./contracts/rollback.md).
3. Replace the 24-hour timer with the maintainer's approval ([R13](./research.md#r13-release-by-explicit-approval)), and correct the comments in both deploy workflows that describe the timer. **Changes a live GitHub setting.**
4. Turn on versioning for the Terraform state storage. **Needs approval.**
5. Save the baseline and rehearse each rollback method. **The two production rehearsals need approval.**

This step releases no application code: workflow files do not start Deploy. The new scripts are under `infrastructure/`, so merging them starts an Infrastructure run, whose plan must show no change. Change the release rule only while no Deploy or Deploy Frontend run is waiting, so that the change cannot release one early. None was waiting on 2027-01-01, after the run for PR #19 was cancelled.

### Step 1: hosting tools

Release two changes, one after the other ([R4](./research.md#r4-terraform-117-and-azure-provider-4x)):

1. **Terraform 1.17**, with the provider still on 3.117. Update the version in all 8 places in the pipelines and in `required_version`. The maintainer's computer moves from 1.15.3 at the same time.
2. **Provider 4.x.** Keep the website's repository link with `ignore_changes`, replace `metric` with `enabled_metric`, commit the lock files (ignored by Git today), and update the Terratest fixtures to match.

**Undo**: restore the state saved before that change, then revert it.

### Step 2: runtime to .NET 10

1. Give each slot its own runtime value in Terraform. Set `DOTNET_ROLL_FORWARD=LatestMajor` on both slots. Runtimes stay at 8.0.
2. Set **staging only** to 10.0. Check that it can return to 8.0, then check today's build on 10.0.
3. Start Deploy by hand. It deploys the current API to staging and checks it. Approve the release to swap.
4. Straight after the swap, merge the prepared change that sets production to 10.0 and staging to 8.0 in Terraform. The plan must show no change. **Until this is merged, make no other infrastructure change**, because it would reverse the swap.

**Undo**: swap. Leave staging alone until production has passed its checks, because it may be the only way back to .NET 8.

### Step 3: API to .NET 10

1. After step 2 is verified, set staging to 10.0. Until then the new API cannot start there, and its health check stops the release.
2. Upgrade the projects and packages, replace `WithOpenApi`, update the Swagger setup and fix the test database registration.
3. Add `global.json`, pin `dotnet-ef` in the tool manifest, and make the pipelines read both.
4. Merge. Deploy puts it on staging. Run the staging checks, then approve the release.

**Undo**: swap. The .NET 8 build returns on .NET 10, as it ran after step 2.

### Step 4: website to Angular 22 and Node 24

1. Upgrade one major version per commit: 20, 21, then 22 with Jest 30. Remove the unused packages first.
2. Pin Node 24 and make the pipelines read `.nvmrc`.
3. Open the pull request, allow its preview address to call the API, and check it in every browser listed in FR-008.
4. Merge, then approve the release.

**Undo**: publish the previous build.

### Step 5: close

Remove the preview address from the allowed origins. Remove `DOTNET_ROLL_FORWARD` once returning to the .NET 8 build is no longer needed. Finish the upgrade record, and update the README, `AGENTS.md`, `CLAUDE.md` and the roadmap. The constitution names .NET 8 and Angular 18, so propose that amendment separately. Close the feature 14 days after the last release.

**Schedule**: there is no fixed wait between merging and releasing. The last release is followed by 14 days of watching.

## Project Structure

### Documentation (this feature)

```text
specs/013-framework-upgrades/
├── spec.md
├── trial-findings.md
├── plan.md                  # This file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── rollback.md
│   └── compatibility.md
├── baseline/                # Step 0: saved results from the live version
├── release-log.md           # Steps 0-5: checks, approvals, rehearsals, times
├── upgrade-record.md        # Every package and tool (FR-019)
└── tasks.md                 # Created by /speckit-tasks
```

### Source Code (repository root)

```text
global.json                              # new: .NET SDK version
.github/workflows/                       # triggers, concurrency, tool versions
infrastructure/
├── environments/dev/{core,data}/        # provider version, lock files, runtime per slot
├── modules/{app-service,static-web-app,monitoring,sql-database}/
├── scripts/rollback-api.ps1             # new
├── scripts/rollback-website.ps1         # new
├── scripts/measure-api.ps1              # new: timing sample for SC-010
└── tests/fixtures/                      # provider version
src/Innoventity.API/
├── Innoventity.API.csproj
├── Program.cs                           # Swagger setup
├── dotnet-tools.json                    # adds dotnet-ef
└── Features/**                          # replaces WithOpenApi
src/Innoventity.Client/
├── package.json, .npmrc, .nvmrc
├── angular.json, tsconfig.json, jest.config.js
└── playwright.config.nightly.ts         # more browsers, used for step 4
tests/Innoventity.API.Tests/             # packages and test database registration
```

**Structure Decision**: Keep the current layout. New files are scripts and version pins only.

## Risks

| Risk | Response |
|---|---|
| A slot cannot be set back to .NET 8 | Tested on staging first; the swapped-out slot stays untouched until production is verified |
| Deploy fails because GitHub runs the migration step outside Azure | Re-run the failed jobs. Out of scope to fix; rollback does not use that step |
| An infrastructure run between the step 2 swap and its Terraform change reverses the swap | The change is prepared in advance and merged at once; no other infrastructure change until then |
| Applying an app setting or allowed origin restarts the live app | Production `/health` is watched during each apply; applies are done at a quiet time |
| A build needed for rollback expires after 90 days | `release-log.md` records the run and its expiry. The build live today expires on 2027-03-31 |
| Staging shares the production database | No published test data; bid checks run on a local copy |
| The timer is removed without an approver, so merges go live at once | Both are changed in one request, then tested with a release that is rejected |
| A slowdown reaches users | Accepted by the owner. Timings run on release day and over the next 14 days; rollback is a swap |

## Approvals needed

Replacing the release timer; adding the `Microsoft.Bcl.Cryptography` pin; sign-in package changes; state storage versioning; each infrastructure apply; the two production rehearsals; each production release.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| API performance is not validated before release (constitution: performance validated, no regressions) | Owner's decision, recorded in the spec's clarifications | A before-and-after test on staging was offered and declined. SC-010 and a fast rollback limit the effect |
| Four changed bid files stay below the 80% score in `AGENTS.md` | Owner's decision; their tests are written in `008` | Writing the tests first was offered and declined. The files may not score lower than today, and the duplicate-bid rule is checked by hand |
