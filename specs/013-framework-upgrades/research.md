# Research: Supported Platform Upgrade

**Feature**: [spec.md](./spec.md) | **Date**: 2027-01-01 | **Earlier trials**: [trial-findings.md](./trial-findings.md)

The trials showed that both upgrades work. This document settles how to release them, how to undo them, and what to do with each package. "Live" facts were read from Azure and GitHub on 2027-01-01 without changing anything.

## R1. API rollback: swap the slots directly

**Decision**: Roll back by running `az webapp deployment slot swap` from the maintainer's computer, through a script that checks first. See [contracts/rollback.md](./contracts/rollback.md).

**Rationale**:

- The release gate, today a 24-hour timer and later an approval (R13), belongs to the GitHub `production` environment. It holds back the workflow job, not Azure, so a swap run by the maintainer is immediate.
- After a release, staging holds the previous version. Azure moves the code, the runtime version, app settings and connection strings together ([Microsoft Learn](https://learn.microsoft.com/en-us/azure/app-service/deploy-staging-slots)), so one swap restores all of them.
- A swap does not touch the database, so the firewall that blocks some pipeline runs cannot block it.

**Three cases where a plain swap does the wrong thing**, which the script must detect:

| Case | Effect | Protection |
|---|---|---|
| A newer build was deployed to staging after the last swap | The swap publishes that build, not the previous one | Compare staging's last deployment time with the last swap time. Azure records both. Live example: staging was deployed at 22:10 on 2027-01-01, after the 11:58 swap, so a swap now would not be a rollback |
| A Deploy run is still waiting at the release gate | It swaps again when it is released and puts the faulty version back. With today's timer that happens by itself | Cancel waiting runs first |
| Staging's runtime was changed after the swap | The old code returns on the new runtime | Require the expected runtime as an input and compare it |

If staging no longer holds the previous version, the fallback is to download that version's build from its GitHub run, deploy it to staging, check it and swap. Builds are kept for 90 days.

**Alternatives considered**: reverting the commit and letting Deploy run (slow: it rebuilds and runs the migration step); an unguarded rollback workflow (a permanent way round the production gate); admin bypass of the timer (works only on a waiting run and still needs a new build).

## R2. Two pipeline faults that would break rollback

**Decision**: Fix both in `deploy.yml` before any upgrade step.

1. **Website changes redeploy the API.** The workflow runs on `src/**`, which includes the website. Merging the website step would overwrite staging and remove the rollback version. Exclude `src/Innoventity.Client/**`.
2. **Overlapping runs can undo each other.** There is no concurrency limit. If two runs wait at once and both are released, both swap: the first publishes the newer build and the second puts the older one back. Add a concurrency group with `cancel-in-progress: true`, which `deploy-frontend.yml` already uses. The newest run wins.

GitHub's documentation does not say clearly how a run waiting at a release gate behaves in a concurrency group, so this is tested before it is relied on.

## R3. Moving the runtime without touching production directly

**Decision**: Give each slot its own runtime setting in Terraform. Change staging, check it, and let the normal Deploy swap carry it to production. Then update Terraform to match what the swap did.

**Rationale**: One hard-coded value sets both slots today. Changing it would move production at the same moment as staging, with no check first (FR-010), and would leave nothing to roll back to. `infra.yml` applies as soon as a change reaches `Main`, with no pause.

`DOTNET_ROLL_FORWARD=LatestMajor` is set on **both** slots beforehand, so that it is present whichever way a swap goes. It lets the .NET 8 build start on .NET 10. It has no effect on a slot that still runs .NET 8.

**Risk**: `az webapp list-runtimes` no longer offers .NET 8 (live). Existing apps keep running, but setting a slot *back* to 8.0 is unproven. So:

- Before production moves, set staging to 10.0, back to 8.0, then to 10.0 again. If 8.0 is refused, the untouched slot is the only way back.
- Do not change staging after the swap until production has passed its checks.

**Alternative considered**: moving the runtime and the API in one swap. It avoids the roll-forward setting, but FR-009 requires separate steps, and a fault would be harder to trace.

## R4. Terraform 1.17 and Azure provider 4.x

**Decision**: First move Terraform from 1.6 to 1.17, as a change of its own. Then move to provider 4.x (4.81.0 was tried) and commit the lock files, which `.gitignore` excludes today, so that every run uses the exact version.

**Terraform version** (checked 2027-01-01):

- The pipelines ask for `~1.6`, which installs 1.6.6. The live state was last written by it. The maintainer's computer has 1.15.3, so the two already differ.
- The newest release is 1.17.3. Trackers say only the newest minor version and the two before it get fixes; HashiCorp's own policy page was not read. On that basis 1.15 would be the next to drop out.
- Read-only plans with 1.17.3 against the live state worked for `data` and `core`, with both the 3.117.1 and 4.81.0 providers. Nothing was added, deleted or replaced, and there were no warnings. The only changes came from placeholder values used for the sign-in key and SQL password.
- Because 1.17.3 also works with today's provider, the two upgrades can be released and undone separately.
- HashiCorp promises that newer 1.x versions read older state, not the reverse. Returning to 1.6 therefore needs the saved state, as with the provider.

**Undoing either change**:

- A newer provider can rewrite the state file in a way the older one cannot read. This was not confirmed for 4.x, so the plan assumes it. The state storage has no versioning and no soft delete (live), so there is nothing to restore from today. Turn on blob versioning first.
- State files contain the connection string and the sign-in key. Versioning keeps them in the same protected storage, which is safer than saving copies locally.
- **5.0 is available** ([HashiCorp](https://www.hashicorp.com/blog/terraform-azurerm-provider-50-now-generally-available)). It is not chosen: it is untried here and has breaking changes of its own. Revisit it in the upgrade record. How long 4.x is maintained was not found.

## R5. No change to stored data

**Decision**: Keep `UseSqlServer` and its default compatibility level. Do not switch to `UseAzureSql`.

**Rationale**: EF Core 10 uses the new `json` column type by default for Azure SQL and compatibility level 170 ([Microsoft Learn](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes)). Adopting it would change columns, which FR-007 forbids. The trial found no pending model changes with the current setup.

**Check**: `dotnet ef migrations has-pending-model-changes` reports none, and there are still 14 migrations.

EF Core 10 also sends lists of values to SQL differently. `SubsectorLookup.cs` uses one when an innovation or an affiliation is saved. Existing tests use an in-memory database, so these saves are also checked on SQL Server.

## R6. Keeping the API contract the same

**Decision**: Save the API description from the live version and compare it with the upgraded one. Every difference must be explained.

- `WithOpenApi` is used 19 times and is deprecated in .NET 10. Five uses set a summary and description, which move to `WithSummary` and `WithDescription`. The other 14 are removed.
- The Swagger tool reads the metadata `WithOpenApi` adds, so removing it can change the description even when responses do not change. Descriptions may differ; paths, schemas, status codes and security may not.

## R7. Measuring response times (SC-010)

**Decision**: Time a fixed set of read requests with one script, against production, before and after the API release.

**Rationale**: SC-010 cannot be judged from recorded traffic. In the last 14 days (live):

| Requests counted | Number | 95% completed within |
|---|---|---|
| Everything recorded | 3,336 | 0.9 ms |
| Without `GET /` and not-found responses | 110 | 2,626 ms |

`GET /` is 84% of the total and is mostly Azure keeping the app awake. With it, SC-010 always passes. Without it, 110 requests are too few for a 10% comparison, and the level is already far above 200 ms because it includes cold starts and failures while staging was being repaired.

The script warms the API up, then sends 50 requests to each of four read endpoints (`/health`, `/industries`, and `/innovations` with and without a taxonomy filter). `/innovations` needs a signed-in user, so the script uses the nightly test account. It runs on three days in each period, and the three runs are combined. It runs only against production, so it is not a pre-release performance test, which the owner ruled out.

Application Insights keeps data for 30 days, so results are saved with the feature documents.

The owner agreed to this on 2027-01-01, and SC-010 now says so.

## R8. Keep the monitoring package at 2.x

**Decision**: Keep `Microsoft.ApplicationInsights.AspNetCore` on 2.22.0 and confirm on staging that it records requests on .NET 10.

**Rationale**: 3.x is rebuilt on OpenTelemetry. Changing how requests are recorded in the same release that SC-004 and SC-010 measure would spoil both comparisons. Move to 3.x after the 14 days.

## R9. Testing the website before release

**Decision**: Check the preview site in Playwright's Chromium, Firefox and WebKit plus its iPhone and Android profiles, then by hand on real devices.

- **The preview site cannot call the API today.** The API allows only the live site and `localhost:4200` (live), and preview addresses differ by pull request. Add a Terraform list of extra allowed origins, fill it for the website step, and empty it afterwards.
- Playwright's WebKit is close to Safari but is not Safari, and Playwright cannot run on a real phone. Real Safari, iPhone and Android checks are done by hand.
- The nightly run stays on Chromium, so its checks do not change.

## R10. Website rollback

**Decision**: Publish the previous build again from the maintainer's computer with the Static Web Apps command-line tool.

**Rationale**: The site is on the Free plan, which has no slots to swap. `swa deploy <folder> --env production` publishes a folder directly ([reference](https://azure.github.io/static-web-apps-cli/docs/cli/swa-deploy)). Every `Main` build is kept for 90 days. No documentation describes this as a rollback method, so it is rehearsed by publishing the build that is already live.

## R11. Tool versions

| Tool | Pinned in | What enforces it |
|---|---|---|
| .NET SDK | `global.json`: 10.0.400, `latestPatch` | The SDK refuses to run and names the version. Both copies on the maintainer's computer (10.0.402 and 10.0.405) satisfy it |
| `dotnet-ef`, `dotnet-stryker` | `dotnet-tools.json` | `dotnet tool restore` |
| Node | `.nvmrc`, plus `engines` and `devEngines` in `package.json` and `engine-strict` in `.npmrc` | npm refuses to install; the Angular tool refuses to build |
| Terraform and providers | `required_version = "~> 1.17.0"` and the lock file; `~1.17.0` in the pipelines | Terraform refuses to run |

Pipelines read `global.json` and `.nvmrc` instead of repeating versions. dotnetup is neither required nor changed.

## R12. Packages

"Approval" means `AGENTS.md` requires the owner's agreement before the change.

| Item | From | To | Decision |
|---|---|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.0 | 10.0.16 | Upgrade. Sign-in code: human review |
| `Microsoft.EntityFrameworkCore.*`, `Mvc.Testing` | 8.0.0 | 10.0.16 | Upgrade together |
| `Microsoft.AspNetCore.OpenApi` | 8.0.0 | none | Remove if nothing uses it after R6, otherwise 10.0.16 |
| `Swashbuckle.AspNetCore` | 6.5.0 | 10.3.1 | Upgrade; 6.5.0 does not fit the new types |
| `Microsoft.Bcl.Cryptography` | indirect | fixed version | Pin to close GHSA-jhxf-6qff-p2jg. **Approval** |
| `System.Text.Json`, `System.Formats.Asn1`, `Microsoft.Data.SqlClient` pins | 8.0.6, 8.0.2, 5.2.3 | none | Remove if the vulnerability check stays clean without them |
| `Microsoft.ApplicationInsights.AspNetCore` | 2.22.0 | same | Keep for now (R8) |
| `BCrypt.Net-Next` | 4.0.3 | same | Keep. It handles passwords and needs no fix |
| `Scalar.AspNetCore` | 1.2.42 | same | Keep if its page loads on .NET 10; it only shows documentation |
| `xunit`, its runner, `Microsoft.NET.Test.Sdk` | 2.5.3, 2.5.3, 17.8.0 | 2.9.3, newest that supports it, 18.13.0 | Upgrade |
| `coverlet.collector` | 6.0.0 | none | Remove; no script or pipeline collects coverage |
| `dotnet-ef` | 8.* in the pipeline | 10.0.16 in the manifest | Upgrade |
| `dotnet-stryker` | 5.1.0 | same | Keep; 5.2.0 and 5.3.0 skip a file. Recheck its coverage on .NET 10 |
| `@angular/*`, `@angular/material`, `@angular/cdk` | 19.2 | 22.3 | Upgrade one major version per commit |
| `@angular-devkit/build-angular` | 19.2 | `@angular/build` 22.3 | Replace. Still has known vulnerabilities, and Jest no longer needs it |
| `@angular/animations` | 19.2 | 22.3 | Keep in step; the app loads animations |
| `@angular/platform-browser-dynamic` | 19.2 | none | Remove if the build and tests pass without it |
| `zone.js` | 0.15 | 0.15 | Keep; Angular 22 accepts it |
| `typescript` | 5.7 | 6.0.3 | Upgrade; Angular 22 accepts only 6.0.x |
| `jest`, `jest-preset-angular`, `jsdom` | 29.7, 14.6, none | 30.5.2, 18.0.0, 29.1.1 | Upgrade in the Angular 22 commit |
| `@testing-library/angular` | 16 | 19.7.0 | Upgrade; also needs `@testing-library/dom` 10 |
| Karma and Jasmine packages, `@types/jasmine` | various | none | Remove with the unused `test` target |
| `@openapitools/openapi-generator-cli` | 2.31 | none | Remove with `api:generate`; it has no configuration and nothing calls it |
| `@playwright/test`, `cross-env`, `rxjs`, `tslib` | current | same | Keep |
| Terraform | 1.6.6 in pipelines, 1.15.3 on the maintainer's computer | 1.17.x | Upgrade first, on its own (R4) |
| Azure provider | 3.117.1 | 4.81.0 | Upgrade (R4) |
| Go test packages for Terratest | Terratest 0.46 | same | Keep; not shipped, and they pass |
| GitHub Actions | current majors | same | Keep |

## R13. Release by explicit approval

**Decision**: On the GitHub `production` environment, remove the 24-hour wait timer and make the maintainer a required reviewer. A merge still builds, tests and, for the API, deploys to staging. The run then stops until the maintainer approves it.

**Rationale**:

- Today every merge goes live by itself after 24 hours, whether or not anyone has looked at it. The timer adds delay but no decision.
- Both deploy workflows already use this environment, so one setting covers the API and the website. No job changes.
- It restores what feature `002` specified: an approval, with 24 hours as its time limit. It was set up as a delay instead.
- Required reviewers are available because the repository is public. On a Free, Pro or Team plan they would stop working if it became private ([GitHub Docs](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments)).

**Settings**, sent in one request so that there is never a moment with neither rule:

| Setting | Value |
|---|---|
| `wait_timer` | 0 |
| `reviewers` | the maintainer |
| `prevent_self_review` | `false`; otherwise the maintainer could not approve their own merges |
| `deployment_branch_policy` | custom, `Main` only, as today |

**What to know**:

- An unapproved run fails after 30 days and changes nothing in production.
- While an API run waits, staging holds the new version, so the quick rollback is not available and `-FromRunId` is needed. Approve or cancel runs promptly.
- The repository owner can still bypass the rule, as today.

**Alternative considered**: a separate workflow started by hand to release. It is equally explicit, but the release would have to find and verify the right build, where an approval belongs to the run that was tested.

**Not covered**: `infra.yml` applies infrastructure changes as soon as they reach `Main`, with no gate. The owner decided on 2027-01-01 to keep it that way. FR-012 is met by running `terraform plan` and reviewing its output in the pull request before merging.

## Still unproven

Each has a check in [quickstart.md](./quickstart.md) before it matters: the .NET 10 build on Linux and Azure, a slot returning to 8.0, a waiting run in a concurrency group, Stryker's coverage on .NET 10, the website rollback tool, and the Playwright journeys on the new versions.
