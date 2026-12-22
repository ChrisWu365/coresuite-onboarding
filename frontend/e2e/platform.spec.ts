import { expect, test } from '@playwright/test'
import { signIn } from './support/sign-in'

// AC-34.16. The administrator creates a company, sees it in the list, suspends and reactivates it; the first company keeps working.
// The stack's seeded account holds the platform right (AC-34.1). The stack sends no email, so the owner invitation is not part of this journey.
test('the administrator creates a company, suspends and reactivates it, and the first company keeps working', async ({ page }) => {
  const name = `E2E Crew ${Date.now()}-${Math.floor(Math.random() * 10_000)}`

  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Platform' }).click()
  await expect(page.getByRole('heading', { name: 'Companies', level: 1 })).toBeVisible()

  // AC-34.5: a new company, Trial with no last day.
  await page.getByRole('button', { name: 'New company' }).click()
  const sheet = page.getByRole('dialog', { name: 'New company' })
  await sheet.getByLabel('Name').fill(name)
  await sheet.getByRole('button', { name: 'Create company' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()
  await expect(page.getByText('Company created')).toBeVisible()

  // AC-34.9: the list shows it as a Trial with no members yet.
  await page.getByRole('link', { name: 'Companies', exact: true }).click()
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name, exact: true }) })
  await expect(row.getByText('Trial', { exact: true })).toBeVisible()
  await expect(row.getByText('No end date')).toBeVisible()

  // AC-34.10: suspending needs a reason.
  await row.getByRole('link', { name, exact: true }).click()
  await page.getByRole('button', { name: 'Change status' }).click()
  const status = page.getByRole('dialog', { name: `Change status of ${name}` })
  await status.getByRole('radio', { name: /^Suspended/ }).click()
  await status.getByRole('button', { name: 'Suspend company' }).click()
  await expect(status.getByText('Give a reason for suspending.')).toBeVisible()
  await status.getByLabel('Reason').fill('E2E check')
  await status.getByRole('button', { name: 'Suspend company' }).click()
  await expect(page.getByText('Status changed')).toBeVisible()
  await expect(page.getByRole('heading', { name, level: 1 }).locator('..').getByText('Suspended', { exact: true })).toBeVisible()

  // Reactivating always makes it Active.
  await page.getByRole('button', { name: 'Change status' }).click()
  const reactivate = page.getByRole('dialog', { name: `Change status of ${name}` })
  await reactivate.getByRole('button', { name: 'Activate company' }).click()
  await expect(page.getByRole('heading', { name, level: 1 }).locator('..').getByText('Active', { exact: true })).toBeVisible()

  // AC-34.25 / AC-34.16: back in the first company, everything still works.
  await page.getByRole('button', { name: /^Back to / }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Members' }).click()
  await expect(page.getByRole('heading', { name: 'Members', level: 1 })).toBeVisible()
})
