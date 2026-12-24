// infrastructure/tests/terratest/sql_database_module_test.go
//
// Narrow module test (Phase 3 #5): applies ONLY the test-only sql-database fixture
// module (tests/fixtures/modules/sql-database — identical to the real module except
// it omits lifecycle.prevent_destroy, so Terratest can clean it up normally; see that
// file's header) via the tests/fixtures/sql-database-only/ fixture, skipping the
// slower/costlier App Service + App Insights that the full
// tests/fixtures/dev-equivalent/ stack provisions.
//
// Scope note: this asserts server existence/state/FQDN via the Azure SDK — the pinned
// azure-sdk-for-go profile (2014-04-01 API) doesn't expose MinimalTlsVersion or
// firewall rules on *sql.Server, so those are NOT re-checked here. They're already
// covered by infrastructure/tests/pester/SqlDatabase.Tests.ps1 against a live
// environment, which is the intended tool for post-apply state validation anyway
// (see infrastructure.md's Terratest-vs-Pester split).
//
// Run time: ~2-3 minutes (vs. ~5-10 for TestDevEnvironmentAppServiceInfra).

package test

import (
	"fmt"
	"testing"

	sqlsdk "github.com/Azure/azure-sdk-for-go/profiles/preview/sql/mgmt/sql"
	"github.com/gruntwork-io/terratest/modules/azure"
	"github.com/gruntwork-io/terratest/modules/terraform"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"
)

func TestSQLDatabaseModule(t *testing.T) {
	t.Parallel() // independent fixture, own resource group/backend — safe alongside the other tests in this package

	requireAzureAuthEnvVars(t)

	uniqueID := uniqueTestID(t)
	testEnv := "test-" + uniqueID
	resourceGroup := fmt.Sprintf("innoventity-%s-rg", testEnv)

	options := &terraform.Options{
		TerraformDir:  "../fixtures/sql-database-only",
		BackendConfig: map[string]interface{}{"path": fmt.Sprintf("terratest-%s.tfstate", uniqueID)},
		Reconfigure:   true,
		Vars: map[string]interface{}{
			"environment":      testEnv,
			"sql_database_sku": "Basic",
		},
		EnvVars: map[string]string{
			"TF_VAR_sql_admin_password": getTestSQLPassword(t),
		},
		NoColor: true,
	}
	defer terraform.Destroy(t, options)
	terraform.InitAndApply(t, options)
	assertIdempotent(t, options)

	sqlServerName := terraform.Output(t, options, "sql_server_name")

	// Non-tautological: query Azure SDK, not terraform.Output comparison back to input.
	// Empty subscriptionID is resolved internally from ARM_SUBSCRIPTION_ID (already
	// required by requireAzureAuthEnvVars above), same convention azure.GetAppService uses.
	sqlServer := azure.GetSQLServer(t, resourceGroup, sqlServerName, "")
	require.NotNil(t, sqlServer, "SQL Server must be provisioned and retrievable via the Azure SDK")
	assert.Equal(t, sqlsdk.ServerStateReady, sqlServer.State, "SQL Server must reach the Ready state")
	assert.NotEmpty(t, sqlServer.FullyQualifiedDomainName, "SQL Server must have an assigned FQDN")
}
