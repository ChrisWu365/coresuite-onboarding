# Slice 43: the cloud-init of the first start and the host key apply reports. Mock provider: no Azure sign-in.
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

run "ac_43_12_no_private_key_reaches_cloud_init" {
  command = plan

  assert {
    condition     = !strcontains(local.cloud_init, "PRIVATE KEY") && !strcontains(local.cloud_init, "ssh_keys")
    error_message = "cloud-init must hold public keys only, and no host key: each VM makes its own."
  }

  assert {
    condition     = strcontains(azurerm_virtual_machine_run_command.host_key.source[0].script, "/etc/ssh/ssh_host_ed25519_key.pub") && !strcontains(azurerm_virtual_machine_run_command.host_key.source[0].script, "ssh_host_ed25519_key ")
    error_message = "The run command must read the public host key only."
  }
}

run "ac_43_12_refuses_files_that_hold_no_public_key" {
  command = plan

  variables {
    deploy_public_key_file = "tests/fixtures/not-a-key.txt"
    backup_recipient_file  = "tests/fixtures/not-a-key.txt"
    fetch_public_key_file  = "tests/fixtures/not-a-key.txt"
  }

  expect_failures = [var.deploy_public_key_file, var.backup_recipient_file, var.fetch_public_key_file]
}

# The real mistakes: naming the private key file instead of its public half (dummy bodies, not real keys).
run "ac_43_12_refuses_an_ssh_private_key_file" {
  command = plan

  variables {
    deploy_public_key_file = "tests/fixtures/ssh-private-key.txt"
    fetch_public_key_file  = "tests/fixtures/ssh-private-key.txt"
  }

  expect_failures = [var.deploy_public_key_file, var.fetch_public_key_file]
}

run "ac_43_12_refuses_the_age_private_key_file" {
  command = plan

  variables {
    backup_recipient_file = "tests/fixtures/age-secret-key.txt"
  }

  expect_failures = [var.backup_recipient_file]
}

run "ac_43_4_cloud_init_runs_bootstrap_vps_sh_with_the_deploy_user_and_both_backup_keys" {
  command = plan

  assert {
    condition     = strcontains(local.cloud_init, base64encode(file("../../bootstrap-vps.sh")))
    error_message = "cloud-init must write deploy/bootstrap-vps.sh as it is in the repository."
  }

  assert {
    condition     = strcontains(local.cloud_init, "[bash, /root/bootstrap-vps.sh, deploy, ${trimspace(file("tests/fixtures/recipient.txt"))}, /root/coresuite-fetch.pub]")
    error_message = "cloud-init must run bootstrap-vps.sh with the deploy user, the age recipient and the fetch key file."
  }

  assert {
    condition     = strcontains(local.cloud_init, "DPkg::Lock::Timeout \"600\";")
    error_message = "apt in bootstrap-vps.sh must wait for unattended-upgrades at the first start, not fail."
  }

  assert {
    condition     = strcontains(azurerm_virtual_machine_run_command.host_key.source[0].script, "cloud-init status --wait")
    error_message = "apply must end only after cloud-init (and so the bootstrap) finished."
  }
}

run "ac_43_1_ac_43_3_outputs_the_host_name_and_the_known_hosts_line" {
  command = apply

  override_resource {
    target = azurerm_public_ip.this
    values = {
      id   = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/coresuite-test/providers/Microsoft.Network/publicIPAddresses/coresuite-test-ip"
      fqdn = "coresuit-hr.eastus.cloudapp.azure.com"
    }
  }

  override_resource {
    target = azurerm_virtual_machine_run_command.host_key
    values = {
      instance_view = [{
        exit_code         = 0
        output            = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIHostKey0000\n"
        error_message     = ""
        execution_message = ""
        execution_state   = "Succeeded"
        start_time        = ""
        end_time          = ""
      }]
    }
  }

  assert {
    condition     = azurerm_public_ip.this.domain_name_label == "coresuit-hr" && azurerm_public_ip.this.allocation_method == "Static"
    error_message = "The same label must give the same host name for every new server."
  }

  assert {
    condition     = output.fqdn == "coresuit-hr.eastus.cloudapp.azure.com"
    error_message = "fqdn must be the public IP's host name."
  }

  assert {
    condition     = output.known_hosts_line == "coresuit-hr.eastus.cloudapp.azure.com ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIHostKey0000"
    error_message = "known_hosts_line must be '<fqdn> <type> <key>'."
  }

  assert {
    condition     = azurerm_subnet_network_security_group_association.this.subnet_id == azurerm_subnet.this.id
    error_message = "The firewall (AC-43.11) must guard the VM's subnet."
  }
}

run "ac_43_3_a_failed_bootstrap_gives_no_known_hosts_line" {
  command = apply
  # A state of its own: in the state of the run above the run command already exists, so its override would not apply.
  state_key = "failed_bootstrap"

  override_resource {
    target = azurerm_virtual_machine_run_command.host_key
    values = {
      instance_view = [{
        exit_code         = 1
        output            = ""
        error_message     = "cloud-init: error"
        execution_message = ""
        execution_state   = "Failed"
        start_time        = ""
        end_time          = ""
      }]
    }
  }

  expect_failures = [azurerm_virtual_machine_run_command.host_key]
}

run "ac_43_12_accepts_an_rsa_deploy_key_as_the_azure_portal_makes_them" {
  command = plan

  variables {
    deploy_public_key_file = "tests/fixtures/deploy-rsa.pub"
  }

  assert {
    condition     = startswith(one(azurerm_linux_virtual_machine.this.admin_ssh_key).public_key, "ssh-rsa ")
    error_message = "An ssh-rsa deploy key must reach the VM's authorized keys."
  }
}
