# tests/fixtures/dev-equivalent/data/main.tf
#
# TEST-ONLY mirror of environments/dev/data/main.tf, for Terratest exclusively.
# Sources the real modules/sql-database, EXCEPT the SQL database — that uses the
# test-only ../../modules/sql-database fixture (identical except it omits
# lifecycle.prevent_destroy; see that file's header for why).
#
# This exists so Terratest never touches environments/dev/{core,data} directly —
# the previous design's shared backend.tf and fixed state key meant every test run
# risked colliding with the real dev environment's Terraform state (confirmed live
# 2026-12-23). This fixture has its own local backend (see backend.tf) instead.
#
# Keep in sync manually with environments/dev/data/main.tf for anything other than
# the module source path and backend — there is no automated drift check.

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
  default = "Central US"  # North Europe, West Europe, and East US all return "ProvisioningDisabled"
                           # for new SQL Servers on this subscription (confirmed via Terratest
                           # 2026-12-23) — a subscription-wide restriction, not quota. Must match
                           # environments/dev/data/main.tf's default.
}

variable "sql_database_sku" {
  type        = string
  description = "Database SKU (Basic for dev, S2 for prod)"
  default     = "Basic"
}

variable "sql_admin_password" {
  type        = string
  sensitive   = true
  description = "SQL Server admin password"
}

variable "developer_cidr" {
  type        = string
  default     = null
  description = "Developer IP address for local SQL firewall rule."
}

# ─────────────────────────────────────────────────────────────────
# Resource Group
# ─────────────────────────────────────────────────────────────────

resource "azurerm_resource_group" "main" {
  name     = "innoventity-${var.environment}-rg"
  location = var.location

  tags = {
    Environment = var.environment
    ManagedBy   = "Terraform"
    Project     = "Innoventity Platform Core (Terratest fixture)"
    CreatedAt   = timestamp()
  }

  lifecycle {
    ignore_changes = [tags["CreatedAt"]]
  }
}

# ─────────────────────────────────────────────────────────────────
# SQL Database module — TEST-ONLY fixture (no prevent_destroy)
# ─────────────────────────────────────────────────────────────────

module "sql" {
  source              = "../../modules/sql-database"
  environment         = var.environment
  resource_group_name = azurerm_resource_group.main.name
  location            = var.location
  sku_name            = var.sql_database_sku
  admin_password      = var.sql_admin_password
  developer_cidr      = var.developer_cidr

  depends_on = [azurerm_resource_group.main]
}

# ─────────────────────────────────────────────────────────────────
# Outputs
# ─────────────────────────────────────────────────────────────────

output "connection_string" {
  value       = module.sql.connection_string
  sensitive   = true
  description = "SQL connection string — copy to core/ apply as -var connection_string=..."
}

output "resource_group_name" {
  value       = azurerm_resource_group.main.name
  description = "Resource group name"
}

output "server_fqdn" {
  value       = module.sql.server_fqdn
  description = "SQL Server fully-qualified domain name"
}

output "sql_server_name" {
  value       = "innoventity-${var.environment}-sql"
  description = "SQL Server resource name"
}

output "sql_server_id" {
  value       = module.sql.sql_server_id
  description = "SQL Server resource ID"
}
