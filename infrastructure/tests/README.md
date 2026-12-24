# Infrastructure Testing — Start Here

A plain-language guide to the two test suites in this folder. If you've never run
either before, start here instead of `infrastructure/README.md` (that one covers
the full provisioning workflow — this one is just testing).

---

## The two suites, in one sentence each

| Suite | Answers the question | Runs against | Needs real Azure? | Runs in CI? |
|-------|----------------------|---------------|--------------------|-------------|
| **Terratest** (`tests/terratest/`, Go) | "Does this Terraform module actually provision correctly?" | Disposable **fixture** copies it provisions and destroys itself (`tests/fixtures/`) | ✅ Yes — creates and destroys real, billable resources | ✅ Yes — `terratest.yml`, on infra PRs + nightly (see [Terratest in CI](#terratest-in-ci-terratestyml)) |
| **Pester** (`tests/pester/`, PowerShell) | "Is the already-deployed `dev`/`test`/`prod` environment configured correctly?" | The real, already-applied environment (read-only `az` queries) | ✅ Yes, but read-only — doesn't create/destroy anything | ✅ Yes — `infra.yml` runs it after every apply |

**Rule of thumb:** changed a `.tf` file in `modules/`? Run **Terratest**. Suspect the
*live* `dev` environment has drifted or is misconfigured? Run **Pester**.

---

## One-time setup

Install once, on any machine you'll run these from:

| Tool | Check you have it | Needed for |
|------|--------------------|-------------|
| Terraform 1.6+ | `terraform -version` | Both |
| Azure CLI, logged in | `az account show` | Both |
| Go 1.21+ | `go version` | Terratest only |
| PowerShell + Pester v5 | `Install-Module Pester -Force` | Pester only |

You'll also need an Azure **service principal** (not just `az login`) for Terratest —
see [Auth: why you need a service principal](#auth-why-you-need-a-service-principal-not-just-az-login) below.

---

## Running Terratest locally

Terratest **creates real Azure resources, waits for them to finish provisioning,
asserts against them, then deletes them again.** Each run costs a small amount of
real money and takes several minutes — this is expected, not a bug.

### Step 1 — Set auth env vars (every new shell)

```powershell
$env:ARM_SUBSCRIPTION_ID = (az account show --query id -o tsv)
$env:ARM_TENANT_ID       = (az account show --query tenantId -o tsv)
$env:ARM_CLIENT_ID       = "<service principal app id>"
$env:ARM_CLIENT_SECRET   = "<service principal secret>"
```

All four are required — see [Auth](#auth-why-you-need-a-service-principal-not-just-az-login)
if you only have the first two and hit an `'az' is not recognized` error.

### Step 2 — Run the tests

```powershell
cd infrastructure/tests/terratest

# Everything (~5-10 min, all 3 tests run in parallel):
go test ./... -timeout 30m -v

# Just one fast narrow test while iterating on a single module (~1-3 min):
go test ./... -run TestAppServiceModule -timeout 10m -v
go test ./... -run TestSQLDatabaseModule -timeout 10m -v
```

A passing run ends with `PASS` and `ok` for each test. Every test cleans up after
itself automatically (`defer terraform.Destroy`) — you don't need to delete
anything by hand on success.

### Step 3 — If a test fails or is interrupted, check for leftovers

This is the one real risk: if a test is killed (Ctrl+C, laptop sleep, crash)
*before* its cleanup step runs, a real resource group is left behind, still
billing. After any abnormal interruption:

```powershell
az group list --query "[?starts_with(name, 'innoventity-test-')].name" -o tsv
```

If anything shows up, confirm it's not someone else's in-progress run, then:

```powershell
az group delete --name <name> --yes --no-wait
```

### What Terratest is actually checking

It does **not** just compare Terraform's own output to itself (that would prove
nothing). For each module it provisions, it separately queries the **Azure SDK**
and asserts real properties — e.g. the App Service actually has `HTTPSOnly = true`
and TLS 1.2 enforced, the SQL Server actually reached `Ready` state. It also
re-runs `terraform plan` immediately after applying and asserts zero changes
(idempotency) — a module that isn't stable under a second apply fails the test.

---

## Running Pester locally

Pester needs an environment that's **already been provisioned** (`terraform apply`
already run against `environments/<env>/`) — it only reads, never applies.

```powershell
./infrastructure/scripts/validate-environment.ps1 -Environment dev
# or just one file:
./infrastructure/scripts/validate-environment.ps1 -Environment dev -TestFile HealthCheck
```

This script reads the Terraform outputs for you (`app_service_name`,
`resource_group_name`, `sql_server_name`) and sets the env vars each `.Tests.ps1`
file needs — you don't need to set anything by hand locally.

---

## Running from the pipeline

### Pester — runs automatically

`infra.yml`'s `pester-infra` job runs 4 of the 6 Pester files after every
`terraform apply` (core + data), using the same pattern as
`validate-environment.ps1` but reading outputs via `terraform output -json`
instead. `HealthCheck.Tests.ps1` runs separately, in `deploy.yml`'s
`pester-health` job, after the application code itself is deployed (it needs a
running app, not just infrastructure). `DeploymentValidation.Tests.ps1` runs
against the deployed frontend in `deploy-frontend.yml`.

Nothing to configure — just watch the `pester-infra` / `pester-health` job in the
Actions tab after a push that touches `infrastructure/**`.

### Terratest in CI (`terratest.yml`)

Terratest runs in CI via its own workflow, `.github/workflows/terratest.yml` —
deliberately **not** on every push (each full run provisions real, billable Azure
resources for ~10-15 minutes):

- **`pull_request`**, scoped to `infrastructure/modules/**` and
  `infrastructure/tests/**` — a required check exactly where it's informative,
  not on every PR.
- **Nightly** (03:00 UTC, 1h after `drift.yml`'s 02:00 run) as a backstop.
- **`workflow_dispatch`** for on-demand runs any time.

It reuses the same `ARM_CLIENT_ID`/`ARM_CLIENT_SECRET`/`ARM_SUBSCRIPTION_ID`/
`ARM_TENANT_ID` secrets `infra.yml`/`drift.yml` already use — no separate
service principal for CI (unlike the local-use recommendation above: CI is
already a single trusted execution context with these secrets, so a second
identity wouldn't reduce blast radius, just add rotation overhead).

**Orphan cleanup**: a CI job can be cancelled mid-run (workflow cancellation,
runner failure, timeout — including Go's own `-timeout`, which doesn't reliably
unwind deferred calls either) the same way Ctrl+C can locally, skipping the
test's own `defer terraform.Destroy`. A **separate** workflow,
`terratest-cleanup.yml` (03:30 UTC nightly + `workflow_dispatch`), deletes any
`innoventity-test-*` resource group whose `CreatedAt` tag (added to every
fixture's resource group specifically for this) is older than 3 hours — well
past the slowest test's real runtime. It's intentionally its own workflow file
rather than a second job in `terratest.yml`: that workflow cancels in-progress
runs when a newer one starts on the same ref, and a cancelled run skips every
not-yet-started job in it (`if: always()` included) — exactly the moment
cleanup would matter most.

---

## Auth: why you need a service principal, not just `az login`

Terraform itself is fine falling back to your `az login` session. But Terratest's
own assertions (`azure.GetAppService`, `azure.GetSQLServer`) use a separate Azure
Go SDK, and on **Windows** specifically, that SDK's CLI-auth fallback shells out
to a literal `az` (not `az.cmd`) and fails with:

```
Invoking Azure CLI failed with the following error: 'az' is not recognized as an internal or external command
```

(Linux CI runners are unaffected — this is Windows-only, which is why it never
surfaced in `infra.yml`.)

**The subtlety that caused this to resurface even with a service principal
configured**: Terraform's `azurerm` provider reads `ARM_CLIENT_ID`/
`ARM_CLIENT_SECRET`/`ARM_TENANT_ID`, but Terratest's own SDK assertions use
`github.com/Azure/go-autorest/autorest/azure/auth`, whose authorizer only
checks for `AZURE_CLIENT_ID`/`AZURE_TENANT_ID` (no `ARM_` prefix — see
`terratest/modules/azure/authorizer.go`). Set only the `ARM_*` vars and
`terraform apply` succeeds completely, but every `azure.GetAppService`/
`azure.GetSQLServer` call still falls through to the broken CLI path, because
as far as that authorizer can tell, no client credentials were ever set.

You don't need to do anything extra about this yourself — `requireAzureAuthEnvVars`
(in `dev_environment_test.go`, shared by all three tests) mirrors your validated
`ARM_*` values onto `AZURE_CLIENT_ID`/`AZURE_CLIENT_SECRET`/`AZURE_TENANT_ID`
automatically before any test body runs. You only ever need to set the four
`ARM_*` vars described below; this is just *why* that's sufficient. The tests
fail fast with a clear message if any of the four are missing, rather than
failing after several minutes of provisioning.

### Creating your own local-use service principal

**Use a dedicated SP for this, not the CI/CD "Innoventity Terraform SP"** (the one
`infra.yml`'s `ARM_CLIENT_ID`/`ARM_CLIENT_SECRET` secrets point to — see
`specs/001-platform-core/teardown.md` §P6). Reasons:

- A credential that provisions/destroys real resources shouldn't also sit in
  plaintext env vars on a laptop — if the laptop is compromised, you want to be
  able to revoke *your* SP without breaking the pipeline.
- Azure AD sign-in logs attribute actions to the SP's name — `innoventity-ci` vs.
  `innoventity-terratest-local-<you>` makes it obvious which runs were CI and
  which were a developer's local test.

**Scope**: subscription-level `Contributor` — same role the project already
documents for the Terraform SP (`infrastructure.md` §Least Privilege Access).
A narrower resource-group scope isn't possible here because Terratest's
fixtures create a *new*, randomly-named resource group
(`innoventity-test-<random>-rg`) every run — the name doesn't exist yet at SP-creation time.

**Create it** (PowerShell — run once per developer machine):

```powershell
$SubscriptionId = az account show --query id -o tsv

az ad sp create-for-rbac `
  --name "innoventity-terratest-local-$env:USERNAME" `
  --role "Contributor" `
  --scopes "/subscriptions/$SubscriptionId" `
  --years 1
```

> `create-for-rbac` only accepts `--years` for credential lifetime (no
> `--end-date` — that flag belongs to the separate `az ad sp credential reset`
> command and will error as "unrecognized arguments" here). `--years 1` is just
> the upper bound the credential is *capable* of lasting; see rotation below for
> why that's fine.

This prints JSON once — capture it immediately, the secret (`password`) is never
shown again:

```json
{
  "appId": "...",       // → ARM_CLIENT_ID
  "password": "...",    // → ARM_CLIENT_SECRET
  "tenant": "...",      // → ARM_TENANT_ID (matches `az account show --query tenantId`)
}
```

Feed it into [Step 1](#step-1--set-auth-env-vars-every-new-shell) above. Don't
paste the secret into a tracked file — exporting it as an env var each session
(or storing it in your OS credential manager / a password manager) is the right
amount of friction for a credential with subscription-wide `Contributor` rights.

**Rotation**: the project's documented policy (`infrastructure.md` §Least
Privilege Access) is 90-day rotation. `--years 1` just sets the credential's
*maximum* lifetime — rotation itself is a manual process, not something the
1-year expiry enforces for you. Every ~90 days, delete the SP and recreate it
with the same command (same name — it'll just mint a new `appId`/secret),
then update wherever you've stored the old secret.

**When you no longer need it** (left the project, got a new machine, suspected
leak), remove it:

```powershell
az ad sp list --display-name "innoventity-terratest-local-$env:USERNAME" --query "[].appId" -o tsv
az ad sp delete --id <appId-from-above>
```

---

## Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| `missing required env var(s) for Azure SDK auth` | One of the 4 `ARM_*` vars isn't set | Re-run [Step 1](#step-1--set-auth-env-vars-every-new-shell) |
| `'az' is not recognized...` | On Windows, without the `AZURE_CLIENT_ID`/`AZURE_CLIENT_SECRET`/`AZURE_TENANT_ID` bridge in `requireAzureAuthEnvVars` | Fixed and confirmed live 2026-12-24 — if you still hit this, confirm your `dev_environment_test.go` has the `os.Setenv("AZURE_...", ...)` lines in `requireAzureAuthEnvVars`; see [Auth](#auth-why-you-need-a-service-principal-not-just-az-login) |
| `Error: A resource with the ID ".../resourceGroups/innoventity-test-<id>-rg" already exists` | Two tests running in parallel got the **same** random ID | Fixed and confirmed live 2026-12-24 — all three tests now call `uniqueTestID(t)` (crypto/rand-backed) instead of terratest's time-seeded `random.UniqueId()`. If you still see this, confirm you're on a version of the test files calling `uniqueTestID(t)`, not `random.UniqueId()` |
| `assert.Equal(t, "1.2", ...)` on App Service TLS version fails with `actual: ""`, even though apply succeeded | `azure.GetAppService`'s basic "Get Site" call doesn't populate nested `SiteConfig` fields like `MinTLSVersion` | Fixed and confirmed live 2026-12-24 — both App Service tests now call `getAppServiceMinTLSVersion(t, ...)`, which queries the Configuration endpoint directly instead |
| `Status: "ProvisioningDisabled"` creating a SQL Server | This Azure subscription blocks SQL creation in North Europe / West Europe / East US | Don't change the region — `Central US` is the confirmed-working default in every fixture and `environments/dev/data/main.tf` |
| `Error: Instance cannot be destroyed` during cleanup | `lifecycle.prevent_destroy = true` in the real `modules/sql-database` | Shouldn't happen via Terratest — it uses the `tests/fixtures/modules/sql-database` copy, which omits this. If you see it, check you didn't point a fixture at the real module by mistake |
| Leftover `innoventity-test-*-rg` resource group after a crash/Ctrl+C | Cleanup `defer` never ran | See [Step 3](#step-3--if-a-test-fails-or-is-interrupted-check-for-leftovers) |
| `APP_SERVICE_NAME env var is required` (Pester) | Ran a `.Tests.ps1` file directly instead of via `validate-environment.ps1` | Use the script — it sets the env vars for you from Terraform outputs |

---

## Directory map

```
tests/
├── pester/      # *.Tests.ps1 — read-only checks against an already-deployed environment
├── terratest/   # *_test.go   — applies+destroys fixtures to prove modules work
└── fixtures/    # Test-only root modules Terratest applies — never environments/dev/ directly
```

For *why* the fixtures exist as separate copies instead of pointing straight at
`environments/dev/`, see `infrastructure/README.md` → Directory Structure and
→ Characterisation Failure Mode Record.
