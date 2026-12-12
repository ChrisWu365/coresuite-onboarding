import { expect, test } from '@playwright/test'
import { onboardWorker } from './support/onboard-worker'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

test('the admin starts and completes the offboarding of an employee', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Offboarding Worker ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)

  // An employee exists only through the activation, and starts Active.
  await onboardWorker(page, request, { name: candidateName, email: `e2e-offboarding-${suffix}@example.com`, role: 'Cleaner' })
  await expect(page.locator('h1 + span')).toHaveText('Active')

  // Any valid date works: a week from now.
  const offboardingDate = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10)

  // Start offboarding: the date is required, then the status changes and the details show.
  await page.getByRole('button', { name: 'Start offboarding' }).click()
  const start = page.getByRole('dialog', { name: 'Start offboarding' })
  await start.getByRole('button', { name: 'Start offboarding' }).click()
  await expect(start.getByText('Enter the offboarding date.')).toBeVisible()
  await start.getByLabel('Offboarding date').fill(offboardingDate)
  await start.getByLabel('Notes (optional)').fill('Moving overseas')
  await start.getByRole('button', { name: 'Start offboarding' }).click()
  await expect(start).toBeHidden()
  // The badge sits right after the name (the history list may also mention the status).
  await expect(page.locator('h1 + span')).toHaveText('Offboarding in progress')
  await expect(page.getByText('Moving overseas')).toBeVisible()

  // Complete it: the employee is Inactive and the list's Inactive filter shows it.
  await page.getByRole('button', { name: 'Complete offboarding' }).click()
  await page.getByRole('dialog', { name: 'Complete offboarding' }).getByRole('button', { name: 'Confirm completion' }).click()
  await expect(page.locator('h1 + span')).toHaveText('Inactive')
  await expect(page.getByRole('button', { name: /offboarding/ })).toBeHidden()

  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('button', { name: 'Inactive', exact: true }).click()
  await expect(page.getByRole('link', { name: candidateName })).toBeVisible()
})
