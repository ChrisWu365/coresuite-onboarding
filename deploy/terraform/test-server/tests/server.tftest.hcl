# Slice 43: the test server's VM, disk, shutdown, tags and firewall. Mock provider: no Azure sign-in.
# Run names start with the AC id.
mock_provider "azurerm" {
  source = "./tests/mocks"
}

variables {
  subscription_id        = "00000000-0000-0000-0000-000000000000"
  admin_username         = "deploy"
  deploy_public_key_file = "tests/fixtures/deploy.pub"
  backup_recipient_file  = "tests/fixtures/recipient.txt"
  fetch_public_key_file  = "tests/fixtures/fetch.pub"
}

run "ac_43_6_spot_vm_with_deallocate_and_a_standard_hdd_disk_by_default" {
  command = plan

  assert {
    condition     = azurerm_linux_virtual_machine.this.priority == "Spot" && azurerm_linux_virtual_machine.this.eviction_policy == "Deallocate" && azurerm_linux_virtual_machine.this.max_bid_price == -1
    error_message = "By default the VM must be Spot, deallocated on eviction, paying at most the regular price."
  }

  assert {
    condition     = azurerm_linux_virtual_machine.this.os_disk[0].storage_account_type == "Standard_LRS" && azurerm_linux_virtual_machine.this.os_disk[0].disk_size_gb == 30
    error_message = "The OS disk must be a 30 GB Standard HDD."
  }
}

run "ac_43_6_spot_false_gives_a_regular_vm_of_the_same_size" {
  command = plan

  variables {
    spot = false
  }

  assert {
    condition     = azurerm_linux_virtual_machine.this.priority == "Regular" && azurerm_linux_virtual_machine.this.eviction_policy == null
    error_message = "spot = false must give a regular VM without an eviction policy."
  }

  assert {
    condition     = azurerm_linux_virtual_machine.this.size == var.vm_size
    error_message = "spot = false must keep the size."
  }
}

run "ac_43_6_the_default_size_is_d2als_v6_on_nvme" {
  command = plan

  assert {
    condition     = azurerm_linux_virtual_machine.this.size == "Standard_D2als_v6" && azurerm_linux_virtual_machine.this.disk_controller_type == "NVMe"
    error_message = "The default size must be Standard_D2als_v6, which attaches its disk only through NVMe."
  }
}

run "ac_43_6_a_b_series_size_uses_scsi" {
  command = plan

  variables {
    spot    = false
    vm_size = "Standard_B2s"
  }

  assert {
    condition     = azurerm_linux_virtual_machine.this.disk_controller_type == "SCSI"
    error_message = "B-series sizes have no NVMe disk controller."
  }
}

run "ac_43_7_shut_down_every_evening_at_22_00_new_zealand_time" {
  command = plan

  assert {
    condition = (azurerm_dev_test_global_vm_shutdown_schedule.this.enabled
      && azurerm_dev_test_global_vm_shutdown_schedule.this.daily_recurrence_time == "2200"
    && azurerm_dev_test_global_vm_shutdown_schedule.this.timezone == "New Zealand Standard Time")
    error_message = "The VM must be shut down at 22:00 New Zealand time."
  }
}

run "ac_43_9_every_taggable_resource_carries_the_three_tags" {
  command = plan

  assert {
    condition = alltrue([for tags in [
      azurerm_virtual_network.this.tags,
      azurerm_network_security_group.this.tags,
      azurerm_public_ip.this.tags,
      azurerm_network_interface.this.tags,
      azurerm_linux_virtual_machine.this.tags,
      azurerm_dev_test_global_vm_shutdown_schedule.this.tags,
      azurerm_virtual_machine_run_command.host_key.tags,
    ] : tags == tomap({ project = "coresuite", environment = "test", "managed-by" = "terraform" })])
    error_message = "Every taggable resource must carry project, environment and managed-by = terraform."
  }
}

run "ac_43_11_the_firewall_allows_tcp_22_80_and_443_inbound_and_nothing_else" {
  command = plan

  assert {
    condition     = sort([for r in azurerm_network_security_group.this.security_rule : r.destination_port_range]) == tolist(["22", "443", "80"])
    error_message = "The firewall must open exactly ports 22, 80 and 443."
  }

  assert {
    condition = alltrue([for r in azurerm_network_security_group.this.security_rule :
    r.protocol == "Tcp" && r.direction == "Inbound" && r.access == "Allow" && r.source_address_prefix == "*"])
    error_message = "Every rule must allow inbound TCP from anywhere (Let's Encrypt and GitHub's runners)."
  }
}

run "ac_43_11_ssh_accepts_keys_only_and_no_root_login" {
  command = plan

  assert {
    condition     = azurerm_linux_virtual_machine.this.disable_password_authentication && azurerm_linux_virtual_machine.this.admin_password == null
    error_message = "The VM must not accept passwords."
  }

  assert {
    condition     = strcontains(local.cloud_init, "PasswordAuthentication no") && strcontains(local.cloud_init, "PermitRootLogin no")
    error_message = "sshd must refuse passwords and root."
  }
}
