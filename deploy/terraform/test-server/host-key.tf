# The VM makes its own SSH host key at the first start. Its public half is read through Azure's API with the human's
# sign-in, so the deploy job's known_hosts entry never depends on trusting a first SSH connection (AC-43.3).
resource "azurerm_virtual_machine_run_command" "host_key" {
  name               = "read-host-key"
  location           = var.location
  virtual_machine_id = azurerm_linux_virtual_machine.this.id
  tags               = local.tags

  source {
    # Waits for cloud-init, so apply ends only after bootstrap-vps.sh finished. Exit 2 is "done with warnings"
    # (deprecated keys in the image's own config); 1 is a failure, shown with cloud-init's details.
    script = <<-EOT
      status=0
      cloud-init status --wait >/dev/null || status=$?
      if [ "$status" -ne 0 ] && [ "$status" -ne 2 ]; then cloud-init status --long >&2; exit 1; fi
      cut -d ' ' -f 1,2 /etc/ssh/ssh_host_ed25519_key.pub
    EOT
  }

  timeouts {
    # Installing Docker and the backup tools takes a few minutes on a small VM.
    create = "30m"
  }

  lifecycle {
    postcondition {
      condition     = self.instance_view[0].exit_code == 0 && can(regex("^ssh-ed25519 [A-Za-z0-9+/=]+$", trimspace(self.instance_view[0].output)))
      error_message = "The server did not finish its set-up or gave no host key: ${self.instance_view[0].error_message}. Read the log with: az vm run-command invoke -g <resource group> -n coresuite-test --command-id RunShellScript --scripts 'tail -n 200 /var/log/cloud-init-output.log'"
    }
  }
}
