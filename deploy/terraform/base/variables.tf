variable "subscription_id" {
  description = "The Azure subscription (az account show --query id -o tsv)."
  type        = string
}

variable "resource_group_name" {
  description = "The resource group that holds every test server; test-server finds it by this name."
  type        = string
  default     = "coresuite-test"
}

variable "location" {
  description = "Region of the resource group. The VM's region is set in test-server and may differ."
  type        = string
  default     = "eastus"
}

variable "environment" {
  description = "Value of the environment tag."
  type        = string
  default     = "test"
}

variable "budget_amount" {
  description = "Monthly budget of the resource group, in the subscription's billing currency."
  type        = number
  default     = 10
}

variable "budget_emails" {
  description = "Who gets the budget emails."
  type        = list(string)

  validation {
    condition     = length(var.budget_emails) > 0
    error_message = "Give at least one email address for the budget."
  }
}

variable "budget_start_date" {
  description = "First month of the budget, e.g. 2026-12-01T00:00:00Z. Read once: later changes are ignored."
  type        = string

  validation {
    # Azure accepts only the first day of a month.
    condition     = can(regex("^[0-9]{4}-[0-9]{2}-01T00:00:00Z$", var.budget_start_date))
    error_message = "budget_start_date must be the first day of a month, e.g. 2026-12-01T00:00:00Z."
  }
}

variable "github_subject_prefix" {
  description = "The start of the OIDC subject GitHub gives this repository's tokens, as `gh api repos/OWNER/REPO/actions/oidc/customization/sub --jq .sub_claim_prefix` prints it."
  type        = string
  default     = "repo:ChrisWu365@207280825/coresuite-onboarding@1480058711"

  validation {
    # Only the immutable format (owner@id/name@id): the name-only format would trust a re-created repository too.
    condition     = can(regex("^repo:[A-Za-z0-9-]+@[0-9]+/[A-Za-z0-9._-]+@[0-9]+$", var.github_subject_prefix))
    error_message = "github_subject_prefix must be GitHub's immutable prefix, e.g. repo:owner@123/name@456 (see the description)."
  }
}
