# Slice 44: the identity that test-server.yml signs in as (OIDC: no password or key is stored in GitHub, AC-44.10).
resource "azurerm_user_assigned_identity" "deployer" {
  name                = "coresuite-ci-deployer"
  resource_group_name = azurerm_resource_group.ci.name
  location            = azurerm_resource_group.ci.location
  tags                = local.tags
}

# Azure accepts a sign-in only when GitHub's token names exactly this subject: the `test` environment of this
# repository, which allows deployments from main only. A branch or a pull request cannot get a token that fits.
# GitHub names the repository by owner and repository id as well as by name (its immutable subject format), so a
# repository deleted and re-created under the same name gets a different subject and cannot sign in.
resource "azurerm_federated_identity_credential" "test" {
  name      = "github-environment-test"
  parent_id = azurerm_user_assigned_identity.deployer.id
  issuer    = "https://token.actions.githubusercontent.com"
  audience  = ["api://AzureADTokenExchange"]
  subject   = "${var.github_subject_prefix}:environment:test"
}

# Contributor's own actions, minus what a test-server run must never do: delete the resource group (the budget and
# this role's scope live there), set budgets, and give anyone a role (Contributor already refuses the last).
resource "azurerm_role_definition" "deployer" {
  name        = "coresuite-test-deployer"
  scope       = azurerm_resource_group.this.id
  description = "Changes resources in the coresuite-test resource group; cannot delete the group, set budgets or assign roles."

  permissions {
    actions = ["*"]
    not_actions = [
      "Microsoft.Resources/subscriptions/resourceGroups/delete",
      "Microsoft.Consumption/*",
      "Microsoft.Authorization/*/Write",
      "Microsoft.Authorization/*/Delete",
      "Microsoft.Authorization/elevateAccess/Action",
    ]
  }

  assignable_scopes = [azurerm_resource_group.this.id]
}

resource "azurerm_role_assignment" "deployer" {
  scope              = azurerm_resource_group.this.id
  role_definition_id = azurerm_role_definition.deployer.role_definition_resource_id
  principal_id       = azurerm_user_assigned_identity.deployer.principal_id
}

# The state blobs only (the container, not the account): the identity for CI, the human for the same state from the
# computer. Entra sign-in is the only way in, so these assignments are the only access.
resource "azurerm_role_assignment" "state_identity" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azurerm_user_assigned_identity.deployer.principal_id
}

resource "azurerm_role_assignment" "state_human" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = data.azurerm_client_config.current.object_id
}
