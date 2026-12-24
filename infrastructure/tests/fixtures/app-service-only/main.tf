# tests/fixtures/app-service-only/main.tf
#
# Narrow Terratest fixture for modules/app-service in isolation — not the full
# dev-equivalent/ stack. Creates only what app-service genuinely needs to apply:
# a resource group, a real (cheap, fast) Log Analytics workspace via modules/monitoring
# (azurerm_monitor_diagnostic_setting validates its target workspace actually exists,
# so this can't be a dummy string), and the app-service module itself. connection_string
# and swa_hostname are plain variables, not real resources — neither is validated by
# Azure at apply time, they're just written into app_settings/CORS config as strings.
#
# No static-web-app or sql-database here — that's the point of a narrow module test;
# the full stack is covered by tests/fixtures/dev-equivalent/.

terraform {
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 3.117"
    }
  }
  required_version = ">= 1.6"
}

provider "azurerm" {
  features {}
}

variable "environment" {
  type    = string
  default = "dev"
}

variable "location" {
  type    = string
  default = "West Europe" # Must match environments/dev/core/main.tf's default — PremiumV3 quota.
}

variable "app_service_sku" {
  type    = string
  default = "P1v3" # B1 has zero quota on this subscription.
}

variable "jwt_secret_key" {
  type      = string
  sensitive = true
}

resource "azurerm_resource_group" "main" {
  name     = "innoventity-${var.environment}-rg"
  location = var.location

  tags = {
    Environment = var.environment
    ManagedBy   = "Terraform"
    Project     = "Innoventity Platform Core (Terratest fixture — app-service only)"
    CreatedAt   = timestamp()
  }

  lifecycle {
    ignore_changes = [tags["CreatedAt"]]
  }
}

module "monitoring" {
  source              = "../../../modules/monitoring"
  environment         = var.environment
  resource_group_name = azurerm_resource_group.main.name
  location            = var.location
  retention_days      = 30

  depends_on = [azurerm_resource_group.main]
}

module "app_service" {
  source                     = "../../../modules/app-service"
  environment                = var.environment
  resource_group_name        = azurerm_resource_group.main.name
  location                   = var.location
  sku_name                   = var.app_service_sku
  jwt_secret_key             = var.jwt_secret_key
  connection_string          = "Server=tcp:placeholder.database.windows.net,1433;Database=Innoventity;User ID=placeholder;Password=placeholder;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
  application_insights_key   = module.monitoring.connection_string
  log_analytics_workspace_id = module.monitoring.workspace_id
  swa_hostname               = "placeholder.azurestaticapps.net"
}

output "app_service_name" {
  value = module.app_service.app_service_name
}

output "resource_group_name" {
  value = azurerm_resource_group.main.name
}
