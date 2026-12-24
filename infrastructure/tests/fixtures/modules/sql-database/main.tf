# tests/fixtures/modules/sql-database/main.tf
#
# TEST-ONLY duplicate of ../../../modules/sql-database, for Terratest exclusively.
# The only intentional difference: no `lifecycle { prevent_destroy = true }` on the
# server or database. That guard is correct and required for the real dev/test/prod
# modules (see modules/sql-database/main.tf H1) — it also makes `terraform.Destroy`
# unable to tear down an ephemeral Terratest-created database (confirmed live
# 2026-12-23: Terraform refuses the *entire* destroy plan rather than partially
# destroying). This fixture exists so Terratest can create and cleanly destroy its
# own throwaway SQL Server/Database without relaxing the production safety guard.
#
# Keep in sync manually with modules/sql-database/main.tf for anything other than
# the prevent_destroy removal — there is no automated drift check between the two.

terraform {
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = ">= 3.116"
    }
  }
  required_version = ">= 1.6"
}

variable "environment" {
  type        = string
  description = "Environment name (dev, test, prod)"
}

variable "resource_group_name" {
  type        = string
  description = "Name of the resource group"
}

variable "location" {
  type        = string
  description = "Azure region"
}

variable "sku_name" {
  type        = string
  description = "Database SKU (Basic, S0, S1, S2)"
}

variable "max_size_gb" {
  type        = number
  description = "Maximum database size in GB"
  default     = 2
}

variable "admin_password" {
  type        = string
  sensitive   = true
  description = "SQL admin password — injected from CI/CD secrets; never stored in source control"
}

variable "developer_cidr" {
  type        = string
  default     = null
  description = "Developer IP address for local SQL access. Null disables the rule."
}

# ─────────────────────────────────────────────────────────────────
# SQL Server
# ─────────────────────────────────────────────────────────────────

resource "azurerm_mssql_server" "main" {
  name                         = "innoventity-${var.environment}-sql"
  resource_group_name          = var.resource_group_name
  location                     = var.location
  version                      = "12.0"
  administrator_login          = "innoventity-admin"
  administrator_login_password = var.admin_password
  minimum_tls_version          = "1.2"

  tags = {
    Environment = var.environment
    ManagedBy   = "Terraform"
    Project     = "Innoventity Platform Core (Terratest fixture)"
  }

  lifecycle {
    # Ignore password changes — Azure SQL password is write-only (can't be read back).
    # Terraform always detects drift even when password hasn't changed.
    ignore_changes = [administrator_login_password]
  }
}

# ─────────────────────────────────────────────────────────────────
# Database
# ─────────────────────────────────────────────────────────────────

resource "azurerm_mssql_database" "main" {
  name        = "Innoventity"
  server_id   = azurerm_mssql_server.main.id
  sku_name    = var.sku_name
  max_size_gb = var.max_size_gb

  tags = {
    Environment = var.environment
    ManagedBy   = "Terraform"
    Project     = "Innoventity Platform Core (Terratest fixture)"
  }
}

# ─────────────────────────────────────────────────────────────────
# Firewall rules
# ─────────────────────────────────────────────────────────────────

resource "azurerm_mssql_firewall_rule" "allow_azure_services" {
  name             = "AllowAzureServices"
  server_id        = azurerm_mssql_server.main.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

resource "azurerm_mssql_firewall_rule" "allow_local_dev" {
  count            = (var.environment == "dev" && var.developer_cidr != null) ? 1 : 0
  name             = "AllowLocalDevelopment"
  server_id        = azurerm_mssql_server.main.id
  start_ip_address = var.developer_cidr
  end_ip_address   = var.developer_cidr
}

# ─────────────────────────────────────────────────────────────────
# Outputs
# ─────────────────────────────────────────────────────────────────

output "connection_string" {
  value       = "Server=tcp:${azurerm_mssql_server.main.fully_qualified_domain_name},1433;Database=${azurerm_mssql_database.main.name};User ID=${azurerm_mssql_server.main.administrator_login};Password=${var.admin_password};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
  sensitive   = true
  description = "SQL connection string"
}

output "server_fqdn" {
  value       = azurerm_mssql_server.main.fully_qualified_domain_name
  description = "SQL Server fully-qualified domain name"
}

output "database_name" {
  value       = azurerm_mssql_database.main.name
  description = "Database name"
}

output "sql_server_name" {
  value       = azurerm_mssql_server.main.name
  description = "SQL Server resource name"
}

output "sql_server_id" {
  value       = azurerm_mssql_server.main.id
  description = "SQL Server resource ID"
}
