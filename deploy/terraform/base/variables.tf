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

variable "github_repository" {
  description = "The repository whose `test` environment may sign in to Azure (owner/name)."
  type        = string
  default     = "ChrisWu365/coresuite-onboarding"
}
