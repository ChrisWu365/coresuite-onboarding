# Slice 43: the kept part (resource group and budget), planned against a mock provider: no Azure sign-in needed.
mock_provider "azurerm" {}

variables {
  subscription_id   = "00000000-0000-0000-0000-000000000000"
  budget_emails     = ["owner@example.com"]
  budget_start_date = "2026-12-01T00:00:00Z"
}

run "ac_43_8_monthly_budget_of_10_usd_emails_at_50_80_and_100_percent" {
  command = plan

  assert {
    condition     = azurerm_consumption_budget_resource_group.this.amount == 10 && azurerm_consumption_budget_resource_group.this.time_grain == "Monthly"
    error_message = "The default budget must be US$10 a month."
  }

  assert {
    condition     = sort([for n in azurerm_consumption_budget_resource_group.this.notification : format("%03d", n.threshold)]) == tolist(["050", "080", "100"])
    error_message = "The budget must email at 50%, 80% and 100%."
  }

  assert {
    condition = alltrue([for n in azurerm_consumption_budget_resource_group.this.notification :
    n.enabled && n.threshold_type == "Actual" && n.operator == "GreaterThanOrEqualTo" && n.contact_emails == tolist(["owner@example.com"])])
    error_message = "Every threshold must email the human when the actual cost reaches it."
  }
}

run "ac_43_8_the_amount_is_a_variable" {
  command = plan

  variables {
    budget_amount = 25
  }

  assert {
    condition     = azurerm_consumption_budget_resource_group.this.amount == 25
    error_message = "budget_amount must set the budget."
  }
}

run "ac_43_8_refuses_a_start_date_that_is_not_the_first_of_a_month" {
  command = plan

  variables {
    budget_start_date = "2026-12-23T00:00:00Z"
  }

  expect_failures = [var.budget_start_date]
}

run "ac_43_9_the_resource_group_carries_the_three_tags" {
  command = plan

  assert {
    condition     = azurerm_resource_group.this.tags == tomap({ project = "coresuite", environment = "test", "managed-by" = "terraform" })
    error_message = "The resource group must carry project, environment and managed-by = terraform."
  }
}
