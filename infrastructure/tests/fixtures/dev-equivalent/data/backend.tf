# tests/fixtures/dev-equivalent/data/backend.tf
#
# Local backend (not azurerm) — see ../core/backend.tf for rationale. Terratest
# supplies a unique `path` per test run via BackendConfig.

terraform {
  backend "local" {}
}
