# tests/fixtures/dev-equivalent/core/main.tf
#
# TEST-ONLY mirror of environments/dev/core/main.tf, for Terratest exclusively.
# Sources the real, unmodified modules/{app-service,monitoring,static-web-app} — none
# of those carry a prevent_destroy guard, so no fixture-only copy is needed for them
# (unlike modules/sql-database; see ../data/main.tf).
#
# Exists so Terratest never touches environments/dev/core directly — the previous
# design's shared backend.tf and fixed state key meant every test run risked
# colliding with the real dev environment's Terraform state (confirmed live
# 2026-12-23). This fixture has its own local backend (see backend.tf) instead.
#
# Keep in sync manually with environments/dev/core/main.tf for anything other than
# the module source paths and backend — there is no automated drift check.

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

# ─────────────────────────────────────────────────────────────────
# Variables
# ─────────────────────────────────────────────────────────────────

variable "environment" {
  type    = string
  default = "dev"
}

variable "location" {
  type    = string
  default = "West Europe"  # PremiumV3 quota is 0 in North Europe on this VS Professional
                            # subscription; West Europe has it available. Must match
                            # environments/dev/core/main.tf's default.
}

variable "app_service_sku" {
  type        = string
  description = "App Service Plan SKU"
  default     = "P1v3"  # PremiumV3 — only P0v3/P1v3/P2v3/P3v3 have non-zero quota on this
                         # subscription. B1 (Basic) fails apply with a SKU-not-available error.
}

variable "jwt_secret_key" {
  type        = string
  sensitive   = true
  description = "JWT signing key (base64, >=32 bytes)"
}

variable "connection_string" {
  type        = string
  sensitive   = true
  description = "SQL connection string from data/ layer"
}

variable "sql_server_id" {
  type        = string
  default     = null
  description = "SQL Server resource ID from data/ layer — optional, enables diagnostic settings"
}

# ─────────────────────────────────────────────────────────────────
# Modules — real, unmodified production modules
# ─────────────────────────────────────────────────────────────────

module "monitoring" {
  source              = "../../../../modules/monitoring"
  environment         = var.environment
  resource_group_name = "innoventity-${var.environment}-rg"
  location            = var.location
  retention_days      = 30
}

module "app_service" {
  source                     = "../../../../modules/app-service"
  environment                = var.environment
  resource_group_name        = "innoventity-${var.environment}-rg"
  location                   = var.location
  sku_name                   = var.app_service_sku
  jwt_secret_key             = var.jwt_secret_key
  connection_string          = var.connection_string
  application_insights_key   = module.monitoring.connection_string
  log_analytics_workspace_id = module.monitoring.workspace_id
  swa_hostname               = module.static_web_app.default_host_name
  enable_staging_slot        = true  # mirrors environments/dev/core/main.tf
}

module "static_web_app" {
  source              = "../../../../modules/static-web-app"
  name                = "innoventity-${var.environment}-web"
  resource_group_name = "innoventity-${var.environment}-rg"
  location            = var.location
  sku_tier            = "Free"
  tags = {
    Environment = var.environment
  }
}

resource "azurerm_monitor_diagnostic_setting" "sql_server" {
  count                      = var.sql_server_id != null ? 1 : 0
  name                       = "innoventity-${var.environment}-sql-diag"
  target_resource_id         = var.sql_server_id
  log_analytics_workspace_id = module.monitoring.workspace_id

  metric {
    category = "AllMetrics"
    enabled  = true
  }
}

# ─────────────────────────────────────────────────────────────────
# Outputs
# ─────────────────────────────────────────────────────────────────

output "app_service_hostname" {
  value       = module.app_service.default_hostname
  description = "App Service hostname"
}

output "app_service_name" {
  value       = module.app_service.app_service_name
  description = "App Service resource name"
}

output "resource_group_name" {
  value       = "innoventity-${var.environment}-rg"
  description = "Resource group name"
}

output "appinsights_name" {
  value       = module.monitoring.app_insights_name
  description = "Application Insights resource name"
}

output "static_web_app_hostname" {
  value       = module.static_web_app.default_host_name
  description = "SWA hostname (without https://)"
}

output "static_web_app_id" {
  value       = module.static_web_app.id
  description = "SWA resource ID"
}
