output "fqdn" {
  description = "The host name: the DOMAIN and VPS_HOST secrets of the production environment."
  value       = azurerm_public_ip.this.fqdn
}

output "known_hosts_line" {
  description = "The VPS_KNOWN_HOSTS secret of the production environment, new after every apply."
  value       = "${azurerm_public_ip.this.fqdn} ${trimspace(azurerm_virtual_machine_run_command.host_key.instance_view[0].output)}"
}
