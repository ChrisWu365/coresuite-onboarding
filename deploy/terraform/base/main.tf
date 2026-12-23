# Kept between tests: the resource group and its budget cost nothing (deploy/README.md, "Test server with Terraform").
locals {
  tags = {
    project      = "coresuite"
    environment  = var.environment
    "managed-by" = "terraform"
  }
}

resource "azurerm_resource_group" "this" {
  name     = var.resource_group_name
  location = var.location
  tags     = local.tags
}

resource "azurerm_consumption_budget_resource_group" "this" {
  name              = "${var.resource_group_name}-monthly"
  resource_group_id = azurerm_resource_group.this.id
  amount            = var.budget_amount
  time_grain        = "Monthly"

  time_period {
    start_date = var.budget_start_date
  }

  dynamic "notification" {
    for_each = [50, 80, 100]
    content {
      enabled        = true
      threshold      = notification.value
      threshold_type = "Actual"
      operator       = "GreaterThanOrEqualTo"
      contact_emails = var.budget_emails
    }
  }

  lifecycle {
    # Azure refuses a start date in the past, so a later apply must not try to send it again (AC-43.5).
    ignore_changes = [time_period]
  }
}
