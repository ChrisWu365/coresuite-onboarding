import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

test('the admin opens the email outbox from the navigation', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Sign in to CoreSuite' })).toBeVisible()
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('complementary').getByRole('link', { name: 'Email outbox' }).click()

  await expect(page).toHaveURL(/\/email-outbox$/)
  await expect(page.getByRole('heading', { name: 'Email outbox' })).toBeVisible()

  // AC-24.8 / AC-24.9: status tabs and Retry all failed in the header; the failed alert only shows when emails failed.
  await expect(page.getByRole('navigation', { name: 'Status filter' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Retry all failed' })).toBeVisible()
  await page.getByRole('navigation', { name: 'Status filter' }).getByRole('button', { name: 'Failed' }).click()
  await expect(page).toHaveURL(/status=Failed/)
})
