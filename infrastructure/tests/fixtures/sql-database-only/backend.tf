# tests/fixtures/sql-database-only/backend.tf
#
# Local backend — see tests/fixtures/dev-equivalent/core/backend.tf for rationale.

terraform {
  backend "local" {}
}
