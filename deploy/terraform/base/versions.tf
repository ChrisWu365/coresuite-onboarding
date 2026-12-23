terraform {
  # Pinned so the lock file, CI and every computer plan with the same Terraform and provider (AC-43.5).
  required_version = "~> 1.17.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.81"
    }
  }
}

# Signs in as the human through `az login`; no secret is stored here or in the state.
provider "azurerm" {
  # The state storage has no shared key: the provider reads and writes its settings with the same sign-in.
  storage_use_azuread = true
  features {}
  subscription_id = var.subscription_id
}
