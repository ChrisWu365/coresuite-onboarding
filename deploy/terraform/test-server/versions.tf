terraform {
  # Pinned so the lock file, CI and every computer plan with the same Terraform and provider (AC-43.5).
  required_version = "~> 1.17.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.81"
    }
  }

  # The state lives in the storage account that base makes (Slice 44, AC-44.12). Entra sign-in only (the human's `az
  # login`, or the CI identity by OIDC); the lease on the blob locks the state, so two runs cannot change it at once.
  backend "azurerm" {
    resource_group_name  = "coresuite-ci"
    storage_account_name = "coresuitetfstate7k2q"
    container_name       = "tfstate"
    key                  = "test-server.tfstate"
    use_azuread_auth     = true
  }
}

# Signs in as the human through `az login`, or in CI as the identity base made (ARM_USE_OIDC); no secret is stored here
# or in the state.
provider "azurerm" {
  features {}
  # The CI identity may change coresuite-test only, so it cannot list or register providers on the subscription: they
  # must be registered beforehand (deploy/README.md, "Test server with Terraform", set-up).
  resource_provider_registrations = "none"
  subscription_id                 = var.subscription_id
}
