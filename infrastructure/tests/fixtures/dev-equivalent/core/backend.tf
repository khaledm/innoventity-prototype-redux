# tests/fixtures/dev-equivalent/core/backend.tf
#
# Local backend (not azurerm) — this fixture's state never needs to be shared with
# anything, so there's no reason to pay for remote-state coordination or risk
# colliding with the real environments/dev/core state. Terratest supplies a unique
# `path` per test run via BackendConfig (-backend-config="path=...") so repeated/
# parallel runs never collide with each other either.

terraform {
  backend "local" {}
}
