# Slice 44: the CI identity, its narrow role and the state storage, planned against a mock provider.
# Run names start with the AC id.
mock_provider "azurerm" {}

# Azure's ids do not exist before apply, so the plan gets fixed ones to compare scopes with.
override_resource {
  target          = azurerm_resource_group.this
  override_during = plan
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test"
  }
}

override_resource {
  target          = azurerm_storage_container.state
  override_during = plan
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-ci/providers/Microsoft.Storage/storageAccounts/coresuitetfstate7k2q/blobServices/default/containers/tfstate"
  }
}

variables {
  subscription_id   = "00000000-0000-0000-0000-000000000000"
  budget_emails     = ["owner@example.com"]
  budget_start_date = "2026-12-01T00:00:00Z"
}

run "ac_44_11_the_role_is_scoped_to_the_test_group_only" {
  command = plan

  assert {
    condition     = azurerm_role_definition.deployer.scope == azurerm_resource_group.this.id
    error_message = "The role must be defined at the coresuite-test resource group."
  }

  assert {
    condition     = azurerm_role_definition.deployer.assignable_scopes == tolist([azurerm_resource_group.this.id])
    error_message = "The role must be assignable at the coresuite-test resource group only."
  }

  assert {
    condition     = azurerm_role_assignment.deployer.scope == azurerm_resource_group.this.id
    error_message = "The role must be assigned at the coresuite-test resource group, not higher."
  }
}

run "ac_44_11_the_role_cannot_delete_the_group_set_budgets_or_assign_roles" {
  command = plan

  assert {
    condition     = tolist(azurerm_role_definition.deployer.permissions[0].actions) == tolist(["*"])
    error_message = "The role starts from every action, like Contributor."
  }

  assert {
    condition = alltrue([for n in [
      "Microsoft.Resources/subscriptions/resourceGroups/delete",
      "Microsoft.Consumption/*",
      "Microsoft.Authorization/*/Write",
      "Microsoft.Authorization/*/Delete",
      "Microsoft.Authorization/elevateAccess/Action",
    ] : contains(azurerm_role_definition.deployer.permissions[0].not_actions, n)])
    error_message = "The role must exclude deleting the group, budgets, and writing or deleting role assignments."
  }
}

run "ac_44_11_the_federated_credential_trusts_only_the_test_environment_of_this_repository" {
  command = plan

  assert {
    condition     = azurerm_federated_identity_credential.test.subject == "repo:ChrisWu365@207280825/coresuite-onboarding@1480058711:environment:test"
    error_message = "Only the test environment of this repository may sign in."
  }

  assert {
    condition     = azurerm_federated_identity_credential.test.issuer == "https://token.actions.githubusercontent.com" && azurerm_federated_identity_credential.test.audience == tolist(["api://AzureADTokenExchange"])
    error_message = "The issuer is GitHub's token service and the audience is Azure's token exchange."
  }
}

run "ac_44_11_the_repository_is_a_variable" {
  command = plan

  variables {
    github_subject_prefix = "repo:someone@1/else@2"
  }

  assert {
    condition     = azurerm_federated_identity_credential.test.subject == "repo:someone@1/else@2:environment:test"
    error_message = "github_subject_prefix must set the subject."
  }
}

run "ac_44_11_the_name_only_subject_format_is_refused" {
  command = plan

  variables {
    github_subject_prefix = "repo:ChrisWu365/coresuite-onboarding"
  }

  expect_failures = [var.github_subject_prefix]
}

run "ac_44_12_identity_and_state_storage_live_in_their_own_group" {
  command = plan

  assert {
    condition     = azurerm_resource_group.ci.name == "coresuite-ci" && azurerm_resource_group.ci.name != azurerm_resource_group.this.name
    error_message = "The identity and the storage must live in coresuite-ci, apart from the group CI may change."
  }

  assert {
    condition     = azurerm_user_assigned_identity.deployer.name == "coresuite-ci-deployer" && azurerm_user_assigned_identity.deployer.resource_group_name == azurerm_resource_group.ci.name
    error_message = "The identity must be coresuite-ci-deployer in coresuite-ci."
  }

  assert {
    condition     = azurerm_storage_account.state.name == "coresuitetfstate7k2q" && azurerm_storage_account.state.resource_group_name == azurerm_resource_group.ci.name
    error_message = "The state account must be coresuitetfstate7k2q in coresuite-ci."
  }
}

run "ac_44_12_state_storage_is_private_entra_only_versioned_and_soft_deleted" {
  command = plan

  assert {
    condition = (azurerm_storage_account.state.account_tier == "Standard" && azurerm_storage_account.state.account_replication_type == "LRS"
    && azurerm_storage_account.state.account_kind == "StorageV2" && azurerm_storage_account.state.min_tls_version == "TLS1_2")
    error_message = "Standard LRS StorageV2 with TLS 1.2."
  }

  assert {
    condition     = azurerm_storage_account.state.shared_access_key_enabled == false && azurerm_storage_account.state.allow_nested_items_to_be_public == false
    error_message = "No shared key and no public blob access: Entra sign-in only."
  }

  assert {
    condition = (azurerm_storage_account.state.blob_properties[0].versioning_enabled == true
      && azurerm_storage_account.state.blob_properties[0].delete_retention_policy[0].days == 30
    && azurerm_storage_account.state.blob_properties[0].container_delete_retention_policy[0].days == 30)
    error_message = "Versioning and 30-day blob and container soft delete."
  }

  assert {
    condition     = azurerm_storage_container.state.name == "tfstate" && azurerm_storage_container.state.container_access_type == "private"
    error_message = "The container tfstate must be private."
  }
}

run "ac_44_12_data_roles_are_on_the_container_for_the_identity_and_the_human" {
  command = plan

  assert {
    condition = (azurerm_role_assignment.state_identity.role_definition_name == "Storage Blob Data Contributor"
      && azurerm_role_assignment.state_human.role_definition_name == "Storage Blob Data Contributor"
      && azurerm_role_assignment.state_identity.scope == azurerm_storage_container.state.id
    && azurerm_role_assignment.state_human.scope == azurerm_storage_container.state.id)
    error_message = "Both roles must be Storage Blob Data Contributor on the container, not the account."
  }
}
