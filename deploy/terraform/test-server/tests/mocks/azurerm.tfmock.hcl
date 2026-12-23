# Shared by every test file: Azure ids in the form the provider checks when one resource is given to another.
mock_data "azurerm_resource_group" {
  defaults = {
    name     = "coresuite-test"
    location = "eastus"
  }
}

mock_resource "azurerm_virtual_network" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/virtualNetworks/coresuite-test-vnet"
  }
}

mock_resource "azurerm_subnet" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/virtualNetworks/coresuite-test-vnet/subnets/default"
  }
}

mock_resource "azurerm_network_security_group" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/networkSecurityGroups/coresuite-test-nsg"
  }
}

mock_resource "azurerm_public_ip" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/publicIPAddresses/coresuite-test-ip"
  }
}

mock_resource "azurerm_network_interface" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/networkInterfaces/coresuite-test-nic"
  }
}

mock_resource "azurerm_linux_virtual_machine" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Compute/virtualMachines/coresuite-test"
  }
}
