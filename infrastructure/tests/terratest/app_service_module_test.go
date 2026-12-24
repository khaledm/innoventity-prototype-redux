// infrastructure/tests/terratest/app_service_module_test.go
//
// Narrow module test (Phase 3 #5): applies ONLY modules/app-service (via the
// tests/fixtures/app-service-only/ fixture — a resource group + a real Log Analytics
// workspace + the app-service module itself), skipping the slower/costlier Static Web
// App and SQL Database that the full tests/fixtures/dev-equivalent/ stack provisions.
// Gives fast feedback on app-service-specific regressions without paying for the
// whole environment every time.
//
// Run time: ~1-2 minutes (vs. ~5-10 for TestDevEnvironmentAppServiceInfra).

package test

import (
	"fmt"
	"testing"

	"github.com/gruntwork-io/terratest/modules/azure"
	"github.com/gruntwork-io/terratest/modules/terraform"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"
)

func TestAppServiceModule(t *testing.T) {
	t.Parallel() // independent fixture, own resource group/backend — safe alongside the other tests in this package

	requireAzureAuthEnvVars(t)

	uniqueID := uniqueTestID(t)
	testEnv := "test-" + uniqueID
	resourceGroup := fmt.Sprintf("innoventity-%s-rg", testEnv)

	options := &terraform.Options{
		TerraformDir:  "../fixtures/app-service-only",
		BackendConfig: map[string]interface{}{"path": fmt.Sprintf("terratest-%s.tfstate", uniqueID)},
		Reconfigure:   true,
		Vars: map[string]interface{}{
			"environment": testEnv,
		},
		EnvVars: map[string]string{
			"TF_VAR_jwt_secret_key": generateRandomBase64(t, 32),
		},
		NoColor: true,
	}
	defer terraform.Destroy(t, options)
	terraform.InitAndApply(t, options)
	assertIdempotent(t, options)

	appServiceName := terraform.Output(t, options, "app_service_name")

	// Non-tautological: query Azure SDK, not terraform.Output comparison back to input.
	appService := azure.GetAppService(t, appServiceName, resourceGroup, "")
	require.NotNil(t, appService, "App Service must be provisioned and retrievable via the Azure SDK")
	assert.True(t, *appService.HTTPSOnly, "App Service must enforce HTTPS-only (https_only = true)")
	assert.Equal(t, "1.2", getAppServiceMinTLSVersion(t, resourceGroup, appServiceName), "App Service must require TLS 1.2 minimum")
}
