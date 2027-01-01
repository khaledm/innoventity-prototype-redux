# Quickstart: Checking Each Upgrade Step

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

How to prove that each step works. Run commands from the repository root in PowerShell, not Git Bash, which rewrites Azure resource IDs. Record every result in `release-log.md`.

## Before you start

- Signed in to Azure (`az login`) and GitHub (`gh auth login`)
- SQL Server LocalDB for the local checks
- The tools the project asks for. To see what is active: `dotnet --version`, `node --version`, `terraform version`

## Step 0: release safety

Changes no platform version.

| Check | Expected |
|---|---|
| Merge a change that touches only `src/Innoventity.Client` | Deploy does **not** start |
| `gh api repos/khaledm/innoventity-prototype-redux/environments/production` | The maintainer is a required reviewer, there is no wait timer, and only `Main` may deploy |
| Start Deploy by hand and **reject** the release | The run stops; production is unchanged |
| Start Deploy twice, the second while the first waits for approval | The first is cancelled and only the second can be approved. Reject it if nothing should go live |
| `rollback-api.ps1 -ExpectedStack 'DOTNETCORE\|8.0' -WhatIf` while staging holds an unreleased build | Stops, because staging is newer than the last swap |
| The same command just after a release | Passes every check and changes nothing |
| Rehearse each method in [rollback.md](./contracts/rollback.md#rehearsal) | Works; each takes under 30 minutes |
| `az storage account blob-service-properties show --account-name innoventitytfstate -g innoventity-tfstate-rg --query isVersioningEnabled` | `true` |

**Save the baseline**, from the live version: API description, per-file mutation scores, website download size, page screenshots at phone and desktop widths, and three runs of the timing script.

## Step 1: hosting tools

```powershell
cd infrastructure/environments/dev/core   # then repeat in ../data
terraform init -upgrade
terraform plan                            # with the variables from infrastructure/README.md
```

| Check | Expected |
|---|---|
| `terraform version` on the computer and in the pipeline logs | 1.17.x in both |
| Plan for `data` and `core`, for each of the two changes | Nothing deleted or replaced; the website's repository link is kept |
| Every other change in the plan | Reviewed in the pull request before merging, because merging applies it |
| Terratest and the infrastructure checks | Pass |
| A second plan after applying | No changes |

## Step 2: runtime

| Check | Expected |
|---|---|
| Set staging to .NET 10, back to 8, then to 10 | Each works and `/health` is healthy. If 8 is refused, record it: the untouched slot is then the only way back |
| Staging `/health` with today's .NET 8 build | `Healthy` |
| Sign in, list industries, list and open innovations against staging | Same results as production |
| Production `/health` while the new app setting is applied | Keeps answering; applying a setting restarts the app |
| After the swap: runtime of each slot | Production `DOTNETCORE\|10.0`, staging `DOTNETCORE\|8.0` |
| Terraform plan after updating the two values | No changes |
| E2E nightly, started by hand | 3 of 3 pass |

Staging uses the **production database**. Anything created there is real, so use the nightly test account and leave drafts unpublished.

## Step 3: API

```powershell
dotnet restore
dotnet build -c Release --no-restore      # zero warnings
dotnet test                               # 434 or more pass
dotnet list package --vulnerable --include-transitive
cd src/Innoventity.API
dotnet tool restore
dotnet ef migrations has-pending-model-changes
```

| Check | Expected |
|---|---|
| Vulnerable packages | No high or critical |
| API description compared with the baseline | Only summaries and descriptions differ |
| Full journeys on a local copy (`npm run e2e`) | Pass |
| BID-1 to BID-6 in the [007 test plan](../007-industry-taxonomy/test-plan.md), on a local copy | Pass, including the duplicate-bid rule |
| Saving an innovation's target Subsectors and an affiliation, on a local copy with SQL Server | Saved correctly |
| Tokens issued by production, used on staging | Accepted; refreshing works |
| Application Insights after calling staging | The requests appear |
| Stryker on .NET 10 compared with the baseline | Same files, and no unexplained loss of mutants |
| `rollback-api.ps1 -ExpectedStack 'DOTNETCORE\|10.0' -WhatIf` after the swap | Passes |

## Step 4: website

```powershell
cd src/Innoventity.Client
npm ci
npm test
npm run build:prod
npm audit --omit=dev
```

| Check | Expected |
|---|---|
| Unit tests | 174 or more pass |
| Shipped packages | No high or critical |
| First-visit download | No more than 10% above the baseline |
| `npm ci` with Node 20 active | Refused, naming the required version |
| Journeys on the preview site in Chromium, Firefox, WebKit, iPhone and Android profiles | Pass |
| The same pages by hand in Safari, on an iPhone and on an Android phone | Match, or the difference is accepted |
| Every page compared with the baseline screenshots | Match, or the difference is accepted |

## Step 5: close

| Check | Expected |
|---|---|
| `upgrade-record.md` compared with the project files and workflows | Every item listed with a decision |
| A fresh checkout set up from the README | Both parts built and tested within 30 minutes |
| `dotnet --version` in PowerShell with and without the profile, and in the editor | 10.0.4xx each time |
| 14 days after the last release | No new faults; failed requests and response times within SC-004 and SC-010 |
