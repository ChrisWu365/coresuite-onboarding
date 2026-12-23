# Made for a test and destroyed afterwards (deploy/README.md, "Test server with Terraform").
locals {
  tags = {
    project      = "coresuite"
    environment  = var.environment
    "managed-by" = "terraform"
  }

  # Type and key only: a comment in the .pub file could break the YAML or name a person.
  fetch_key = join(" ", slice(split(" ", trimspace(file(var.fetch_public_key_file))), 0, 2))

  cloud_init = templatefile("${path.module}/cloud-init.yaml.tftpl", {
    # Read from the repository on every plan, never copied, so the server always gets the current script.
    bootstrap = base64encode(file("${path.module}/../../bootstrap-vps.sh"))
    user      = var.admin_username
    recipient = trimspace(file(var.backup_recipient_file))
    fetch_key = local.fetch_key
  })
}

data "azurerm_resource_group" "base" {
  name = var.resource_group_name
}

resource "azurerm_virtual_network" "this" {
  name                = "coresuite-test-vnet"
  location            = var.location
  resource_group_name = data.azurerm_resource_group.base.name
  address_space       = ["10.42.0.0/16"]
  tags                = local.tags
}

resource "azurerm_subnet" "this" {
  name                 = "default"
  resource_group_name  = data.azurerm_resource_group.base.name
  virtual_network_name = azurerm_virtual_network.this.name
  address_prefixes     = ["10.42.1.0/24"]
}

# 80 for Let's Encrypt, 443 for the app, 22 for the deploy job from GitHub's runners (whose addresses change), so every
# rule is open to any source. Azure's default rules deny every other inbound connection.
resource "azurerm_network_security_group" "this" {
  name                = "coresuite-test-nsg"
  location            = var.location
  resource_group_name = data.azurerm_resource_group.base.name
  tags                = local.tags

  dynamic "security_rule" {
    for_each = { ssh = { port = "22", priority = 100 }, http = { port = "80", priority = 110 }, https = { port = "443", priority = 120 } }
    content {
      name                       = "allow-${security_rule.key}"
      priority                   = security_rule.value.priority
      direction                  = "Inbound"
      access                     = "Allow"
      protocol                   = "Tcp"
      source_port_range          = "*"
      destination_port_range     = security_rule.value.port
      source_address_prefix      = "*"
      destination_address_prefix = "*"
    }
  }
}

resource "azurerm_subnet_network_security_group_association" "this" {
  subnet_id                 = azurerm_subnet.this.id
  network_security_group_id = azurerm_network_security_group.this.id
}

resource "azurerm_public_ip" "this" {
  name                = "coresuite-test-ip"
  location            = var.location
  resource_group_name = data.azurerm_resource_group.base.name
  allocation_method   = "Static"
  sku                 = "Standard"
  domain_name_label   = var.domain_name_label
  tags                = local.tags
}

resource "azurerm_network_interface" "this" {
  name                = "coresuite-test-nic"
  location            = var.location
  resource_group_name = data.azurerm_resource_group.base.name
  tags                = local.tags

  ip_configuration {
    name                          = "primary"
    subnet_id                     = azurerm_subnet.this.id
    private_ip_address_allocation = "Dynamic"
    public_ip_address_id          = azurerm_public_ip.this.id
  }
}

resource "azurerm_linux_virtual_machine" "this" {
  name                = "coresuite-test"
  location            = var.location
  resource_group_name = data.azurerm_resource_group.base.name
  size                = var.vm_size
  priority            = var.spot ? "Spot" : "Regular"
  eviction_policy     = var.spot ? "Deallocate" : null
  max_bid_price       = var.spot ? -1 : null # -1: pay up to the regular price, never evicted for price
  # v6 and newer sizes attach disks only through NVMe (Dalsv6, Dasv6); B-series and v5 sizes need SCSI.
  disk_controller_type            = can(regex("_v[6-9]$", var.vm_size)) ? "NVMe" : "SCSI"
  admin_username                  = var.admin_username
  disable_password_authentication = true
  network_interface_ids           = [azurerm_network_interface.this.id]
  custom_data                     = base64encode(local.cloud_init)
  tags                            = local.tags

  admin_ssh_key {
    username   = var.admin_username
    public_key = trimspace(file(var.deploy_public_key_file))
  }

  os_disk {
    name                 = "coresuite-test-os"
    caching              = "ReadWrite"
    storage_account_type = "Standard_LRS"
    disk_size_gb         = 30
  }

  source_image_reference {
    publisher = "Canonical"
    offer     = "ubuntu-24_04-lts"
    sku       = "server"
    version   = "latest"
  }

  lifecycle {
    # custom_data only runs at the first start, and changing it replaces the VM: a later change to bootstrap-vps.sh
    # must not delete a running test server. The next new server gets the current script.
    ignore_changes = [custom_data]
  }
}

# The auto-shutdown also deallocates, so a forgotten server stops costing compute every evening.
resource "azurerm_dev_test_global_vm_shutdown_schedule" "this" {
  virtual_machine_id    = azurerm_linux_virtual_machine.this.id
  location              = var.location
  enabled               = true
  daily_recurrence_time = "2200"
  timezone              = "New Zealand Standard Time"
  tags                  = local.tags

  notification_settings {
    enabled = false
  }
}
