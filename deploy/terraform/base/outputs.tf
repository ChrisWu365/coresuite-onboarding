output "resource_group_name" {
  description = "Give this to test-server as resource_group_name."
  value       = azurerm_resource_group.this.name
}

output "client_id" {
  description = "The CI identity's client id: the AZURE_CLIENT_ID variable of the GitHub test environment."
  value       = azurerm_user_assigned_identity.deployer.client_id
}

output "tenant_id" {
  description = "The AZURE_TENANT_ID variable of the GitHub test environment."
  value       = data.azurerm_client_config.current.tenant_id
}

output "state_storage_account_name" {
  description = "The storage account that holds the state of test-server (named in test-server/versions.tf)."
  value       = azurerm_storage_account.state.name
}

output "state_resource_group_name" {
  description = "The resource group of that storage account and of the CI identity."
  value       = azurerm_resource_group.ci.name
}
