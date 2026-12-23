variable "subscription_id" {
  description = "The Azure subscription (az account show --query id -o tsv)."
  type        = string
}

variable "resource_group_name" {
  description = "The resource group made by base; found by name, so the two states stay apart."
  type        = string
  default     = "coresuite-test"
}

variable "location" {
  description = "Region of the VM. Pick one with node scripts/azure-prices.mjs; Terraform never picks it."
  type        = string
  default     = "eastus"
}

variable "environment" {
  description = "Value of the environment tag."
  type        = string
  default     = "test"
}

variable "domain_name_label" {
  description = "Gives the host name <label>.<location>.cloudapp.azure.com, the same for every new server. coresuit-hr on purpose: the host name the earlier production server had."
  type        = string
  default     = "coresuit-hr"
}

variable "vm_size" {
  description = "VM size with 2 vCPU and 4 GB of memory that Azure offers as Spot (Standard_D2als_v6: the cheapest Spot price found, 2026-12-23). Standard_B2s has no Spot price; it is the cheapest with spot = false."
  type        = string
  default     = "Standard_D2als_v6"
}

variable "spot" {
  description = "true: Spot VM (cheap, Azure may take it back). false: regular VM of the same size."
  type        = bool
  default     = true
}

variable "admin_username" {
  description = "The deploy user: the VPS_USER secret of the production environment."
  type        = string

  validation {
    # Goes into cloud-init's command line and the user's home path.
    condition     = can(regex("^[a-z_][a-z0-9_-]{0,31}$", var.admin_username)) && var.admin_username != "root"
    error_message = "admin_username must be a Linux user name (lower case letters, digits, _ and -), not root."
  }
}

variable "deploy_public_key_file" {
  description = "File with the public half of the VPS_SSH_KEY secret (ssh-ed25519 or ssh-rsa: the Azure portal makes RSA keys), outside the repository."
  type        = string

  validation {
    condition     = can(regex("^(ssh-ed25519|ssh-rsa) [A-Za-z0-9+/=]+( .*)?$", trimspace(file(var.deploy_public_key_file))))
    error_message = "deploy_public_key_file must hold one ssh-ed25519 or ssh-rsa public key (the .pub file), never a private key."
  }
}

variable "backup_recipient_file" {
  description = "File with the age public key that encrypts backups (age-keygen -y <key file> | Out-File -Encoding ascii <this file>), outside the repository."
  type        = string

  validation {
    # The same rule as bootstrap-vps.sh: a classic age public key only, so the private key file is refused.
    condition     = can(regex("^age1[0-9a-z]{58}$", trimspace(file(var.backup_recipient_file))))
    error_message = "backup_recipient_file must hold only the classic age public key (age1..., 62 characters)."
  }
}

variable "fetch_public_key_file" {
  description = "File with the public SSH key that fetches backups (coresuite-backup.pub), outside the repository."
  type        = string

  validation {
    condition     = can(regex("^ssh-ed25519 [A-Za-z0-9+/=]+( .*)?$", trimspace(file(var.fetch_public_key_file))))
    error_message = "fetch_public_key_file must hold one ssh-ed25519 public key (the .pub file), never a private key."
  }
}
