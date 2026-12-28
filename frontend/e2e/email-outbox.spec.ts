import { expect, test } from '@playwright/test'
import { signIn } from './support/sign-in'

test('the admin opens the email outbox from the navigation', async ({ page }) => {
  await signIn(page)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('complementary').getByRole('link', { name: 'Email outbox' }).click()

  await expect(page).toHaveURL(/\/app\/email-outbox$/)
  await expect(page.getByRole('heading', { name: 'Email outbox' })).toBeVisible()

  // AC-24.8 / AC-24.9: status tabs and Retry all failed in the header; the failed alert only shows when emails failed.
  await expect(page.getByRole('navigation', { name: 'Status filter' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Retry all failed' })).toBeVisible()
  await page.getByRole('navigation', { name: 'Status filter' }).getByRole('button', { name: 'Failed' }).click()
  await expect(page).toHaveURL(/status=Failed/)
})
