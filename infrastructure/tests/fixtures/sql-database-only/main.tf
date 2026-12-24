# tests/fixtures/sql-database-only/main.tf
#
# Narrow Terratest fixture for the sql-database module in isolation — not the full
# dev-equivalent/ stack (which also provisions App Service, App Insights, etc.).
# Uses the test-only ../modules/sql-database fixture (no prevent_destroy), NOT the
# real modules/sql-database — see that fixture's header comment for why.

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
  default = "Central US" # Must match environments/dev/data/main.tf's default — the only region confirmed to allow new SQL Server creation on this subscription.
}

variable "sql_database_sku" {
  type    = string
  default = "Basic"
}

variable "sql_admin_password" {
  type      = string
  sensitive = true
}

resource "azurerm_resource_group" "main" {
  name     = "innoventity-${var.environment}-rg"
  location = var.location

  tags = {
    Environment = var.environment
    ManagedBy   = "Terraform"
    Project     = "Innoventity Platform Core (Terratest fixture — sql-database only)"
    CreatedAt   = timestamp()
  }

  lifecycle {
    ignore_changes = [tags["CreatedAt"]]
  }
}

module "sql" {
  source              = "../modules/sql-database"
  environment         = var.environment
  resource_group_name = azurerm_resource_group.main.name
  location            = var.location
  sku_name            = var.sql_database_sku
  admin_password      = var.sql_admin_password

  depends_on = [azurerm_resource_group.main]
}

output "sql_server_name" {
  value = module.sql.sql_server_name
}

output "resource_group_name" {
  value = azurerm_resource_group.main.name
}
