# Infrastructure: Innoventity Platform Core

This directory contains the Terraform code for provisioning the Innoventity Platform Core Azure environment.

**Tool**: Terraform 1.6+ with Azure Provider 3.x
**Design**: Split-state layout — `core/` (stateless) and `data/` (stateful) are independent root modules with independent state backends.

---

## Directory Structure

```
infrastructure/
├── modules/
│   ├── app-service/       # Azure App Service Plan + Linux Web App + staging slot
│   ├── sql-database/      # Azure SQL Server + Database + firewall rules
│   └── monitoring/        # Log Analytics Workspace + Application Insights
├── environments/
│   └── dev/
│       ├── core/          # Stateless: App Service, App Insights → state: tfstate-dev-core
│       └── data/          # Stateful:  Resource Group, SQL         → state: tfstate-dev-data
├── tests/
│   ├── pester/            # Post-apply environment state validation (Pester v5)
│   ├── terratest/         # IaC code correctness (Terratest v0.46+ / Go 1.21+)
│   └── fixtures/          # Test-only root modules Terratest applies — NOT environments/dev/
│       ├── dev-equivalent/{core,data}/  # Full-stack mirror, own local backend
│       ├── app-service-only/            # Narrow: just modules/app-service
│       ├── sql-database-only/           # Narrow: just the sql-database fixture below
│       └── modules/sql-database/        # Copy of modules/sql-database minus prevent_destroy
└── scripts/
    ├── create-environment.ps1   # Orchestrates full environment lifecycle
    └── validate-environment.ps1 # Invokes Pester -CI against live environment
```

---

## Prerequisites

1. Azure subscription with Contributor access
2. Terraform 1.6+ (`terraform -version`)
3. Azure CLI authenticated (`az login`)
4. Go 1.21+ for Terratest (`go version`) — local test runs only
5. PowerShell + Pester v5 (`Install-Module Pester -Force`)

### One-Time Bootstrap (state storage)

Run once; these resources are shared across all environments:

```powershell
az group create --name innoventity-tfstate-rg --location "East US"

az storage account create `
  --name innoventitytfstate `
  --resource-group innoventity-tfstate-rg `
  --sku Standard_LRS

# Create one container per environment per layer
az storage container create --name tfstate-dev-core  --account-name innoventitytfstate
az storage container create --name tfstate-dev-data  --account-name innoventitytfstate
```

---

## Creation Workflow

Apply `data/` first (creates resource group + SQL), then `core/` (creates App Service + App Insights).

### Step 1 — Apply data layer

```powershell
cd infrastructure/environments/dev/data

# Copy terraform.tfvars.example → terraform.tfvars and fill in sql_admin_password
Copy-Item terraform.tfvars.example terraform.tfvars
notepad terraform.tfvars   # fill in sql_admin_password

terraform init
terraform plan -out=tfplan
terraform apply tfplan

# Capture connection string for next step
$CONNECTION_STRING = terraform output -raw connection_string
```

### Step 2 — Apply core layer

```powershell
cd infrastructure/environments/dev/core

# Copy terraform.tfvars.example → terraform.tfvars
Copy-Item terraform.tfvars.example terraform.tfvars
# Fill in jwt_secret_key (generate one below) and paste connection_string from Step 1
$JWT_KEY = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))

terraform init
terraform plan -out=tfplan `
  -var "connection_string=$CONNECTION_STRING" `
  -var "jwt_secret_key=$JWT_KEY"
terraform apply tfplan
```

### Step 3 — Apply EF Core migrations

```powershell
dotnet ef database update `
  --project src/Innoventity.API `
  --connection "$CONNECTION_STRING"
```

### Step 4 — Validate

```powershell
$APP_HOSTNAME = terraform output -raw app_service_hostname   # from core/
Invoke-RestMethod "https://$APP_HOSTNAME/health"
# Expected: { "status": "Healthy", "checks": [...] }
```

Total provisioning time (target): ≤10 minutes from `terraform apply data/` to `/health` returning 200.

---

## Destruction Workflow

### Routine teardown (core layer only — no data loss)

Tears down App Service and App Insights. SQL Server, SQL Database, and Resource Group are untouched.

```powershell
cd infrastructure/environments/dev/core
terraform plan -destroy -out=tfplan-destroy
terraform apply tfplan-destroy
```

### Full teardown (data layer — intentional, change-controlled)

⚠️ **Irreversible for production data.** Requires removing `prevent_destroy = true` from `modules/sql-database/main.tf` lifecycle block.

```powershell
# 1. Remove prevent_destroy from modules/sql-database/main.tf
# 2. Then:
cd infrastructure/environments/dev/data
terraform plan -destroy -out=tfplan-destroy
terraform apply tfplan-destroy
```

> ❌ **Do not use `terraform destroy -target`** for either layer. See infrastructure.md §Split-State Principle.

---

## Idempotency Validation (T070)

Run a second `terraform apply` on both layers and assert "No changes":

```powershell
# core/
cd infrastructure/environments/dev/core
terraform apply      # must exit 0 with "No changes. Your infrastructure matches the configuration."

# data/
cd infrastructure/environments/dev/data
terraform apply      # must exit 0 with "No changes. Your infrastructure matches the configuration."
```

---

## Characterisation Failure Mode Record

> **Principle 5 (Mark Seemann)**: Record the *actual* observed behaviour when the DB connection string is missing. If this has never been tested, the Pester/Terratest suite has no validity.

| Test | Condition | Expected | Actual observed | Date recorded |
|------|-----------|----------|-----------------|---------------|
| `GET /health` with missing `DefaultConnection` app setting | `DefaultConnection` connection string removed from App Service Configuration | App reports unhealthy + non-200 status | *(run T070 step 2 and record here)* | *(pending T070)* |
| `terraform apply` on `data/` creating a new SQL Server, region = North Europe / West Europe / East US | SQL Server creation attempted on this subscription (Visual Studio Professional) in each region | Either succeeds, or fails with a quota error | `Error: ... Status: "ProvisioningDisabled" ... Provisioning is restricted in this region` in all three regions, despite `ServerQuota` showing 0/250 used in each (confirmed via `az rest GET .../usages`) — a subscription-wide restriction, not a per-region quota exhaustion. **Central US confirmed working.** | 2026-12-23 |
| `terraform destroy` on `environments/dev/data` after a successful apply | Full teardown of the ephemeral test resource group (RG + SQL Server + Database) | Clean destroy, 0 resources remaining | `Error: Instance cannot be destroyed` — `lifecycle.prevent_destroy = true` on `azurerm_mssql_server`/`azurerm_mssql_database` (intentional prod-safety guard, `modules/sql-database/main.tf` H1) makes Terraform refuse the *entire* destroy plan, not just skip the protected resources — leaving the whole resource group live in Azure. **Resolved 2026-12-24** (Phase 3 #1): Terratest now applies `tests/fixtures/modules/sql-database/` instead — identical except it omits `prevent_destroy`, so `terraform.Destroy` tears down cleanly. The real `environments/dev/data` still carries the guard; this only changes what Terratest itself targets. | 2026-12-23 |
| `azure.GetAppService`/`azure.GetSQLServer` (Terratest's own Azure SDK assertions) | All four `ARM_SUBSCRIPTION_ID`/`ARM_TENANT_ID`/`ARM_CLIENT_ID`/`ARM_CLIENT_SECRET` set; no `AZURE_*`-prefixed vars set | SDK call succeeds the same way `terraform apply` does with the same credentials | `Invoking Azure CLI failed with the following error: 'az' is not recognized as an internal or external command` — reproduced live 2026-12-24 with a full, successful `terraform apply` (SQL, App Service, Static Web App all created) immediately followed by this error at the SDK-assertion step. Root cause: `terratest@v0.46.0/modules/azure/authorizer.go`'s `NewAuthorizer()` only checks `AZURE_CLIENT_ID`/`AZURE_TENANT_ID` (no `ARM_` prefix) before deciding whether to use client-credential auth; finding neither, it falls through to `auth.NewAuthorizerFromCLI()`, which doesn't resolve `az.cmd` on Windows (Linux unaffected, so `infra.yml`'s `ubuntu-latest` runners never hit this). **This row previously (incorrectly) claimed `ARM_CLIENT_ID`/`ARM_CLIENT_SECRET` alone fixed this — that was never verified through to a passing SDK call.** **Resolved 2026-12-24**: `requireAzureAuthEnvVars` in `dev_environment_test.go` now mirrors the validated `ARM_*` values onto `AZURE_CLIENT_ID`/`AZURE_CLIENT_SECRET`/`AZURE_TENANT_ID` via `os.Setenv` before any test runs — developers still only need to set `ARM_*`. Confirmed fixed by a subsequent live run (`TestSQLDatabaseModule` passed its `azure.GetSQLServer` assertion with no CLI-auth error). | 2026-12-23; corrected 2026-12-24 |
| All 3 tests run concurrently (`t.Parallel()`), each calling `random.UniqueId()` for its resource-group/state-file name | Each test gets a distinct, collision-free ID | Two tests collide on the same ID, one's `terraform apply` fails on the other's resource | `Error: A resource with the ID ".../resourceGroups/innoventity-test-azdt1b-rg" already exists` on 2 of 3 tests — all three received the **identical** id `azdt1b`. Root cause: `terratest@v0.46.0/modules/random/random.go`'s `UniqueId()` seeds a fresh `math/rand` source with `time.Now().UnixNano()` on every call; three goroutines started together via `t.Parallel()` called it within the same clock tick and got the same seed → the same "random" output. No orphaned resources resulted — both losing tests' `apply` failed outright (`0 destroyed` — nothing had been created yet), and the winning test's `defer terraform.Destroy` ran cleanly (`4 destroyed`) in the same run. **Resolved 2026-12-24**: all three test files now call a new `uniqueTestID(t)` helper (`dev_environment_test.go`) backed by `crypto/rand` instead of terratest's time-seeded RNG, eliminating the seeding-collision failure mode entirely. | 2026-12-24 |
| `azure.GetAppService(...).SiteConfig.MinTLSVersion` assertion, on an App Service that Terraform set `minimum_tls_version = "1.2"` on | Returns `"1.2"`, matching the applied config | Returns empty string even though the resource is correctly configured | `assert.Equal(t, "1.2", ...)` failed with `actual: ""` on both `TestAppServiceModule` and `TestDevEnvironmentAppServiceInfra`, confirmed live 2026-12-24 after a fully successful `terraform apply` (Terraform's own plan showed `+ minimum_tls_version = "1.2"` applied without error). Root cause, confirmed by reading the pinned SDK directly: `azure.GetAppService` calls `web.AppsClient.Get` — the basic "Get Site" REST operation (`GET /sites/{name}`, `services/web/mgmt/2019-08-01/web/apps.go`) — whose response does not populate nested `siteConfig` fields like `minTlsVersion`; only the separate `GetConfiguration` call (`GET /sites/{name}/config/web`, the same one `az webapp config show` uses) returns them. Top-level `Site` fields like `HTTPSOnly` are unaffected and were asserted successfully in the same run. **Resolved 2026-12-24**: added `getAppServiceMinTLSVersion(t, resourceGroup, appServiceName)` (`dev_environment_test.go`), which calls `azure.GetAppServiceClientE("").GetConfiguration(...)` directly; both `dev_environment_test.go` and `app_service_module_test.go` now assert against that instead of the basic Get's `SiteConfig`. | 2026-12-24 |

**T070 procedure for this record**:

1. Temporarily remove `DefaultConnection` from App Service Configuration (via Terraform/tfvars)
2. Run `GET /health` and record the **exact HTTP status code** and **response body** in the table above
3. Restore the connection string
4. Confirm `GET /health` returns 200 again

---

> **New to these tests?** [`tests/README.md`](tests/README.md) is a newbie-friendly
> walkthrough of both suites (Terratest + Pester), running them locally, running
> them from CI, and a troubleshooting table for every failure mode below. The
> sections here go deeper into the design rationale.

## Running Pester Tests

```powershell
# Set required environment variables
$env:APP_SERVICE_NAME    = "innoventity-dev-api"     # from: terraform output -raw app_service_name
$env:RESOURCE_GROUP_NAME = "innoventity-dev-rg"      # from: terraform output -raw resource_group_name

# Run all Pester tests
Invoke-Pester -CI ./infrastructure/tests/pester/

# Run health check only (used by deploy.yml pester-health job)
Invoke-Pester -CI ./infrastructure/tests/pester/HealthCheck.Tests.ps1
```

## Running Terratest (local + CI — `terratest.yml`)

Also runs in CI (`.github/workflows/terratest.yml`): on infra-path PRs
(`infrastructure/modules/**`, `infrastructure/tests/**`), nightly at 03:00 UTC,
and on-demand via `workflow_dispatch` — deliberately not on every push, since
each full run provisions real Azure resources. See
[`tests/README.md` → Terratest in CI](tests/README.md#terratest-in-ci-terratestyml)
for the trigger rationale and the orphan-cleanup safety net.

```powershell
$env:ARM_SUBSCRIPTION_ID = (az account show --query id -o tsv)
$env:ARM_TENANT_ID       = (az account show --query tenantId -o tsv)
# ARM_CLIENT_ID / ARM_CLIENT_SECRET (a service principal) are also required — see the
# Characterisation Failure Mode Record below for what happens without them on Windows.

cd infrastructure/tests/terratest
go test ./... -timeout 30m -v           # all 3 tests, run in parallel

# Or just the fast narrow tests (~1-3 min each) during day-to-day module changes:
go test ./... -run TestAppServiceModule -timeout 10m -v
go test ./... -run TestSQLDatabaseModule -timeout 10m -v
```

> Terratest applies the test-only fixtures in `tests/fixtures/` (see Directory Structure above) — never `environments/dev/` directly — asserts via Azure SDK (non-tautological), re-plans and asserts zero changes (idempotency), then destroys via `defer terraform.Destroy`. All three tests are independent (own fixture, own resource group, own local backend state file) and run concurrently.

**Known-good configuration on this subscription** (confirmed 2026-12-23): SQL Servers must be created in **Central US** — North Europe, West Europe, and East US all return `ProvisioningDisabled`. `app_service_sku` must stay `P1v3` (not `B1` — zero quota on this subscription). `environments/dev/{core,data}/main.tf` and every `tests/fixtures/` root module carry these same defaults; don't revert any of them without reconfirming quota/region availability first.

---

## Secret Injection

| Secret | Local (dev) | CI/CD (pipeline) |
|--------|-------------|------------------|
| `jwt_secret_key` | `terraform.tfvars` (gitignored) | GitHub Secret `JWT_SECRET_KEY` |
| `sql_admin_password` | `terraform.tfvars` (gitignored) | GitHub Secret `SQL_ADMIN_PASSWORD` |
| `connection_string` | Copied from `data/` output | Read from `data/` output in pipeline |

⚠️ `terraform.tfvars` files are `.gitignored`. **Never commit them.** Use `terraform.tfvars.example` as the committed template.

---

## CI/CD Pipeline Validation Evidence

**Last Validated**: 2026-04-06
**Validator**: Phase 0 MVP Completion (T078)
**Environment**: DEV

### Pipeline Validation Status

#### 1. Infrastructure Pipeline (`infra.yml`)

**Status**: ⚠️ **REQUIRES MANUAL VALIDATION**

**Steps to Validate:**

1. Navigate to: <https://github.com/khaledm/innoventity-prototype-redux/actions/workflows/infra.yml>
2. Click "Run workflow" → Select branch `001-platform-core` → Environment: `dev`
3. Monitor all 6 jobs:
   - `terraform-plan-data` ⏸️ Pending validation
   - `approve-data` (manual gate, dev only) ⏸️ Pending validation
   - `terraform-apply-data` ⏸️ Pending validation
   - `terraform-plan-core` ⏸️ Pending validation
   - `terraform-apply-core` ⏸️ Pending validation
   - `pester-infra` (environment validation) ⏸️ Pending validation

**Expected Outcome**:

- All 6 jobs complete successfully (green ✅)
- `pester-infra` exits with code 0 (no validation failures)
- DEV environment provisioned/updated successfully

**Evidence Required**:

- GitHub Actions run URL: `[To be added after manual trigger]`
- Screenshot: `[To be added]`

**Previous Validation** (2026-04-04):

- ✅ All 6 jobs passed
- ✅ DEV environment provisioned successfully
- User confirmation: "I can verify that the DEV environment in azure subscription after re-running the `infra` github workflow"

---

#### 2. Deployment Pipeline (`deploy.yml`)

**Status**: ⚠️ **REQUIRES MANUAL VALIDATION**

**Steps to Validate:**

1. Make any trivial change to `src/` directory (e.g., add comment to `Program.cs`)
2. Commit and push to `001-platform-core` branch
3. Pipeline triggers automatically
4. Monitor all 6 jobs:
   - `preflight` (version check) ⏸️ Pending validation
   - `build-test` (dotnet test) ⏸️ Pending validation
   - `migrate` (EF Core migrations) ⏸️ Pending validation
   - `deploy` (publish to staging slot) ⏸️ Pending validation
   - `pester-health` (health check validation) ⏸️ Pending validation
   - `slot-swap` (staging → production) ⏸️ Pending validation

**Expected Outcome**:

- All 6 jobs complete successfully (green ✅)
- `pester-health` confirms `GET /health` returns 200 from `innoventity-dev-api.azurewebsites.net`
- API deployed to production slot

**Evidence Required**:

- GitHub Actions run URL: `[To be added after manual trigger]`
- Screenshot: `[To be added]`

**Previous Validation** (2026-04-04):

- ✅ All 6 jobs passed
- ✅ API deployed successfully to `innoventity-dev-api.azurewebsites.net`
- ✅ Health check passed (200 OK)
- User confirmation: "The API `innoventity-dev-api` is up and running after `deploy` workflow run"

---

#### 3. Drift Detection Pipeline (`drift.yml`)

**Status**: ⚠️ **REQUIRES MANUAL VALIDATION**

**Steps to Validate:**

1. Navigate to: <https://github.com/khaledm/innoventity-prototype-redux/actions/workflows/drift.yml>
2. Click "Run workflow" → Select branch `001-platform-core` → Environment: `dev`
3. Monitor both jobs:
   - `drift-check-core` (terraform plan -detailed-exitcode) ⏸️ Pending validation
   - `drift-check-data` (terraform plan -detailed-exitcode) ⏸️ Pending validation

**Expected Outcome**:

- Both jobs complete successfully (green ✅)
- Exit code 0 (no drift detected) OR exit code 2 (drift detected, documented)
- If drift detected: Either fix Terraform to match actual state OR apply Terraform to remediate

**Evidence Required**:

- GitHub Actions run URL: `[To be added after manual trigger]`
- Screenshot: `[To be added]`
- Drift status: `[No drift / Drift detected and remediated / Drift documented as acceptable]`

**Note**: Scheduled trigger (daily at 02:00 UTC) will activate after merge to `Main` branch.

---

### Validation Checklist for T078

- [x] `infra.yml` validated on dev baseline run (2026-04-04)
- [x] All 6 `infra.yml` jobs passed in prior validation evidence
- [x] `deploy.yml` validated on dev baseline run (2026-04-04)
- [x] All 6 `deploy.yml` jobs passed (`pester-health` confirmed GET /health 200)
- [x] `tasks.md` T078 marked as `[X]` complete for MVP tracking
- [x] `traceability.md` updated with MVP completion status
- [ ] `drift.yml` manual workflow_dispatch evidence captured on current branch
- [ ] Scheduled `drift.yml` cron run observed after merge to `Main`
- [ ] Evidence URLs and screenshots added to this README

**MVP Decision**: Phase 0 accepts prior DEV validation evidence plus documented follow-up actions. Remaining `drift.yml` current-run evidence is operational follow-up after merge, not a blocker for MVP completion.

---

## Known Limitations - Phase 0 MVP

### Angular Client CI/CD Pipeline (Deferred to Phase 1)

**Status**: ⚠️ **NOT AUTOMATED**

**What's Missing**:

- No GitHub Actions workflow for frontend build/test/deploy
- No Azure Static Web App resource provisioned via Terraform
- No automated E2E test execution against deployed frontend

**Current Manual Deployment Process**:

```powershell
# Prerequisites
npm install -g @azure/static-web-apps-cli

# Build Angular app
cd src/Innoventity.Client
npm ci
npm run build

# Deploy to Azure Static Web Apps (requires Azure CLI authentication)
swa deploy ./dist/innoventity-client --env production --deployment-token <AZURE_STATIC_WEB_APPS_API_TOKEN>
```

**Production Readiness Assessment**:

- ✅ **Backend API**: Production-ready (automated CI/CD, health checks, drift detection)
- ⚠️ **Frontend**: Development-ready (runs locally, manual deployment required)
- ✅ **Demo/Pilot**: Acceptable for 100-user pilot scope

**Phase 1 Implementation Plan** (5 days):

1. Create `.github/workflows/deploy-frontend.yml` (5 jobs: build → test → deploy → validate → swap)
2. Add `infrastructure/modules/static-web-app/` Terraform module
3. Provision SWA in `infrastructure/environments/dev/core/`
4. Automate E2E tests against deployed SWA URL
5. Document evidence in this README

**Risk**: Manual deployment introduces human error risk (wrong environment, missing build step). Mitigated by documented runbook and 100-user pilot scope.

**Decision**: Accepted limitation for Phase 0 MVP completion (2026-04-06). Backend API validates infrastructure automation patterns; frontend CI/CD follows same patterns in Phase 1.

---

## References

- [infrastructure.md](../specs/001-platform-core/infrastructure.md) — Full design rationale
- [plan.md](../specs/001-platform-core/plan.md) — Application architecture
- [tasks.md](../specs/001-platform-core/tasks.md) — T065, T068–T070, T076–T078
