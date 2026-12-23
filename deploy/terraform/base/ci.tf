# Slice 44: where the Terraform state of test-server lives. A group of its own, apart from the one CI may change
# (coresuite-test): the identity that CI signs in as must not be able to edit its own role, its own trust or the state
# storage (AC-44.11, AC-44.12).
locals {
  ci_resource_group_name = "coresuite-ci"
  state_account_name     = "coresuitetfstate7k2q" # Globally unique; test-server/versions.tf repeats it.
}

data "azurerm_client_config" "current" {}

resource "azurerm_resource_group" "ci" {
  name     = local.ci_resource_group_name
  location = var.location
  tags     = local.tags
}

resource "azurerm_storage_account" "state" {
  name                     = local.state_account_name
  resource_group_name      = azurerm_resource_group.ci.name
  location                 = azurerm_resource_group.ci.location
  account_tier             = "Standard"
  account_replication_type = "LRS"
  account_kind             = "StorageV2"
  min_tls_version          = "TLS1_2"

  # Entra sign-in only: no storage key exists that could be copied or leaked, and no blob is ever public.
  shared_access_key_enabled       = false
  allow_nested_items_to_be_public = false

  # An overwritten or deleted state can be brought back for 30 days.
  blob_properties {
    versioning_enabled = true

    delete_retention_policy {
      days = 30
    }

    container_delete_retention_policy {
      days = 30
    }
  }

  tags = local.tags
}

resource "azurerm_storage_container" "state" {
  name                  = "tfstate"
  storage_account_id    = azurerm_storage_account.state.id
  container_access_type = "private"
}
