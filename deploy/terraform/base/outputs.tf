output "resource_group_name" {
  description = "Give this to test-server as resource_group_name."
  value       = azurerm_resource_group.this.name
}
