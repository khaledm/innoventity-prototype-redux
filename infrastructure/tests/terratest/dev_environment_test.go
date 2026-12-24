// infrastructure/tests/terratest/dev_environment_test.go
//
// Terratest v0.46+ / Go 1.21+
// IaC code correctness — provisions a real Azure environment from the test-only
// fixtures in tests/fixtures/dev-equivalent/ (NOT environments/dev/ directly — see
// that directory's README for why), asserts via Azure SDK (non-tautological), then
// destroys via defer terraform.Destroy.
//
// Prerequisites:
//   - ARM_SUBSCRIPTION_ID, ARM_TENANT_ID, ARM_CLIENT_ID, ARM_CLIENT_SECRET env vars set
//   - Terraform 1.6+ on PATH
//   - Go 1.21+ on PATH
//
// Run: go test ./... -timeout 30m -v
//
// Characterisation failure mode (Principle 5 — Mark Seemann):
//   See infrastructure/README.md §Characterisation Failure Mode Record for failure
//   modes already observed and reproduced live (subscription-wide SQL region
//   restriction, prevent_destroy vs. test cleanup, Windows CLI-auth SDK bug) and for
//   the still-pending T070 step 2 (missing-connection-string health check).

package test

import (
	"context"
	"crypto/rand"
	"encoding/base64"
	"encoding/hex"
	"fmt"
	"os"
	"strings"
	"testing"

	"github.com/gruntwork-io/terratest/modules/azure"
	"github.com/gruntwork-io/terratest/modules/terraform"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"
)

// TestDevEnvironmentAppServiceInfra provisions both layers (data + core) from the
// test-only fixtures in ../fixtures/dev-equivalent/ and validates that the App
// Service is reachable and correctly configured via the Azure SDK.
//
// D1=OptionA: HTTP /health assertion removed — the app container is not deployed in this
// Terraform-only run, so the health endpoint is not expected to return 200. Infrastructure
// correctness (HTTPS-only, TLS, resource existence) is asserted via azure.GetAppService.
//
// Run time: ~5-10 minutes (Azure provisioning).
func TestDevEnvironmentAppServiceInfra(t *testing.T) {
	t.Parallel() // independent fixture, own resource group/backend — safe alongside the other tests in this package

	requireAzureAuthEnvVars(t) // fail in milliseconds, not after ~10 minutes of live provisioning

	uniqueID := uniqueTestID(t)
	testEnv := "test-" + uniqueID
	resourceGroup := fmt.Sprintf("innoventity-%s-rg", testEnv)

	// Both fixtures declare `backend "local" {}` (see their backend.tf) rather than the
	// real environments/dev/{core,data}'s shared azurerm remote backend — this is what
	// makes it safe to apply/destroy repeatedly without any risk of touching the real
	// dev environment's state (confirmed live 2026-12-23 that sharing a backend key is a
	// real collision risk, not a theoretical one). BackendConfig still gives each run its
	// own state *file* so concurrent/repeated local runs don't collide with each other.
	dataBackend := map[string]interface{}{"path": fmt.Sprintf("terratest-%s-data.tfstate", uniqueID)}
	coreBackend := map[string]interface{}{"path": fmt.Sprintf("terratest-%s-core.tfstate", uniqueID)}

	// Step 1: Apply data layer (resource group + SQL, via the test-only sql-database
	// fixture module — see tests/fixtures/modules/sql-database/main.tf for why it's a
	// separate copy rather than the real modules/sql-database).
	// Secrets (sql_admin_password below, jwt_secret_key in coreOptions) are passed via
	// EnvVars (TF_VAR_*), not Vars — Vars become literal `-var name=value` CLI args, which
	// Terratest echoes verbatim into its own logs (confirmed live: both secrets appeared in
	// plaintext in command-echo lines this session), defeating the .tf files' own
	// `sensitive = true` markers. EnvVars never appear on the command line.
	dataOptions := &terraform.Options{
		TerraformDir:  "../fixtures/dev-equivalent/data",
		BackendConfig: dataBackend,
		// Reconfigure is required because InitAndApply reuses this directory's local
		// .terraform/ cache across runs; the `path` above changes every run, and without
		// this Terraform errors on "backend configuration changed" from the second run on.
		Reconfigure: true,
		Vars: map[string]interface{}{
			"environment":      testEnv,
			"sql_database_sku": "Basic",
		},
		EnvVars: map[string]string{
			"TF_VAR_sql_admin_password": getTestSQLPassword(t),
		},
		NoColor: true,
	}
	defer terraform.Destroy(t, dataOptions)
	terraform.InitAndApply(t, dataOptions)
	assertIdempotent(t, dataOptions)

	connectionString := terraform.Output(t, dataOptions, "connection_string")

	// Step 2: Apply core layer (App Service + App Insights)
	// app_service_sku is pinned to P1v3 (the fixture's own default) rather than B1:
	// this Azure subscription has zero quota for Basic-tier Linux App Service Plans —
	// B1 would fail apply with a SKU-not-available error, not a Terraform bug.
	coreOptions := &terraform.Options{
		TerraformDir:  "../fixtures/dev-equivalent/core",
		BackendConfig: coreBackend,
		Reconfigure:   true,
		Vars: map[string]interface{}{
			"environment":       testEnv,
			"app_service_sku":   "P1v3",
			"connection_string": connectionString,
		},
		EnvVars: map[string]string{
			"TF_VAR_jwt_secret_key": generateRandomBase64(t, 32),
		},
		NoColor: true,
	}
	// core/ must be destroyed before data/ — its resources live inside the resource
	// group data/ owns, so destroying data/ first would delete them out from under
	// core/'s own state, turning its later destroy into confusing "not found" errors.
	// Go defers run LIFO, so this one is registered second to run first.
	defer terraform.Destroy(t, coreOptions)
	terraform.InitAndApply(t, coreOptions)
	assertIdempotent(t, coreOptions)

	appServiceName := terraform.Output(t, coreOptions, "app_service_name")

	// Non-tautological: query Azure SDK — asserts correct infra config, not tautological output comparison
	appService := azure.GetAppService(t, appServiceName, resourceGroup, "")
	require.NotNil(t, appService,
		"App Service must be provisioned and retrievable via the Azure SDK")
	assert.True(t, *appService.HTTPSOnly,
		"App Service must enforce HTTPS-only (https_only = true)")
	assert.Equal(t, "1.2", getAppServiceMinTLSVersion(t, resourceGroup, appServiceName),
		"App Service must require TLS 1.2 minimum")
}

// getAppServiceMinTLSVersion queries the App Service Configuration endpoint directly
// (the same one `az webapp config show` uses), instead of reading
// azure.GetAppService(...).SiteConfig.MinTLSVersion.
//
// Reproduced live 2026-12-24: that assertion failed with actual == "" even though
// Terraform had correctly applied minimum_tls_version = "1.2" and the resource existed —
// terratest's azure.GetAppService calls the basic "Get Site" REST operation
// (web.AppsClient.Get), whose response does not populate nested siteConfig fields like
// minTlsVersion; only the dedicated GetConfiguration call returns them. Top-level Site
// fields (e.g. HTTPSOnly, asserted just above this call) are unaffected and come back
// correctly from the basic Get.
func getAppServiceMinTLSVersion(t *testing.T, resourceGroup string, appServiceName string) string {
	t.Helper()
	client, err := azure.GetAppServiceClientE("")
	require.NoError(t, err)
	config, err := client.GetConfiguration(context.Background(), resourceGroup, appServiceName)
	require.NoError(t, err)
	require.NotNil(t, config.SiteConfig, "App Service configuration response had no SiteConfig")
	return string(config.MinTLSVersion)
}

// assertIdempotent re-plans with the same options immediately after an apply and fails
// the test if Terraform would make any further changes. Automates the "second apply ->
// no changes" check (T070) that was previously only a documented manual step
// (infrastructure/README.md §Idempotency Validation), so a module regression that
// breaks idempotency is caught by the test suite itself, not just by hand.
func assertIdempotent(t *testing.T, options *terraform.Options) {
	t.Helper()
	exitCode := terraform.PlanExitCode(t, options)
	// -detailed-exitcode: 0 = no changes, 2 = changes pending (1 would already have
	// failed inside PlanExitCode via require.NoError).
	assert.Equal(t, 0, exitCode,
		"re-plan after apply must show zero changes (idempotency) — exit code 2 means "+
			"this module isn't stable under repeated apply")
}

// requireAzureAuthEnvVars fails the test immediately if the ARM_* auth env vars this
// suite depends on are missing, instead of discovering it only after ~10 minutes of live
// Azure provisioning (reproduced live 2026-12-23: a run failed at the final assertion step
// solely because ARM_SUBSCRIPTION_ID wasn't set, after the full apply had already run).
//
// It also mirrors the ARM_* values onto AZURE_CLIENT_ID/AZURE_CLIENT_SECRET/AZURE_TENANT_ID.
// Terraform's azurerm provider and Terratest's own Azure SDK assertions (azure.GetAppService,
// azure.GetSQLServer) authenticate via two different libraries that read two different env var
// prefixes: azurerm reads ARM_*, but github.com/Azure/go-autorest/autorest/azure/auth (used by
// terratest/modules/azure's NewAuthorizer) only checks AZURE_CLIENT_ID/AZURE_TENANT_ID — see
// that package's authorizer.go. Without AZURE_*, it silently falls through to its Azure-CLI
// fallback (auth.NewAuthorizerFromCLI()), which fails on Windows (see this file's header
// comment and infrastructure/README.md's Characterisation Failure Mode Record). Reproduced
// live 2026-12-24: terraform apply succeeded completely on all three tests with only ARM_*
// set, but every azure.GetAppService/azure.GetSQLServer call still hit the CLI-fallback bug —
// setting ARM_CLIENT_ID/ARM_CLIENT_SECRET alone does NOT fix this, contrary to what the
// Characterisation record previously (incorrectly) concluded.
func requireAzureAuthEnvVars(t *testing.T) {
	t.Helper()
	required := []string{"ARM_SUBSCRIPTION_ID", "ARM_TENANT_ID", "ARM_CLIENT_ID", "ARM_CLIENT_SECRET"}
	var missing []string
	for _, name := range required {
		if os.Getenv(name) == "" {
			missing = append(missing, name)
		}
	}
	if len(missing) > 0 {
		t.Fatalf("missing required env var(s) for Azure SDK auth: %s — set these before running "+
			"(see this file's header comment); terraform apply/destroy alone can fall back to your "+
			"`az login` session, but the Azure SDK assertions this test makes cannot", strings.Join(missing, ", "))
	}

	os.Setenv("AZURE_CLIENT_ID", os.Getenv("ARM_CLIENT_ID"))
	os.Setenv("AZURE_CLIENT_SECRET", os.Getenv("ARM_CLIENT_SECRET"))
	os.Setenv("AZURE_TENANT_ID", os.Getenv("ARM_TENANT_ID"))
}

// getTestSQLPassword returns the SQL admin password for Terratest runs.
// It reads TERRATEST_SQL_ADMIN_PASSWORD from the environment so that CI pipelines
// can supply a secret without committing credentials. When the variable is absent
// (local runs without a configured secret) a cryptographically random base64 value
// is generated and used for that test run only; it is never stored anywhere.
func getTestSQLPassword(t *testing.T) string {
	t.Helper()
	if pw := os.Getenv("TERRATEST_SQL_ADMIN_PASSWORD"); pw != "" {
		return pw
	}
	return generateRandomBase64(t, 16)
}

// uniqueTestID returns a cryptographically random, lowercase hex ID used to namespace
// per-run resource groups and state files, safe for concurrent use across the t.Parallel()
// tests in this package.
//
// Terratest's own random.UniqueId() (github.com/gruntwork-io/terratest/modules/random)
// seeds a fresh math/rand source with time.Now().UnixNano() on every single call. Reproduced
// live 2026-12-24 on Windows: all three tests in this package, started together via
// t.Parallel(), called it within the same clock tick and received the IDENTICAL id
// "azdt1b" — all three then tried to create a resource group with the same name, and
// Terraform correctly refused ("A resource with the ID ... already exists"), failing two
// of three tests. crypto/rand has no seeding step to collide on.
func uniqueTestID(t *testing.T) string {
	t.Helper()
	buf := make([]byte, 5)
	if _, err := rand.Read(buf); err != nil {
		t.Fatalf("uniqueTestID: crypto/rand.Read failed: %v", err)
	}
	return hex.EncodeToString(buf) // 10 lowercase hex chars
}

// generateRandomBase64 generates a cryptographically random base64-encoded string
// from n random bytes.  For n=32 the output is 44 characters — the minimum length
// required by the jwt_secret_key Terraform variable validation (≥44 chars, HS256).
func generateRandomBase64(t *testing.T, n int) string {
	t.Helper()
	buf := make([]byte, n)
	_, err := rand.Read(buf)
	if err != nil {
		t.Fatalf("generateRandomBase64: crypto/rand.Read failed: %v", err)
	}
	return base64.StdEncoding.EncodeToString(buf)
}
