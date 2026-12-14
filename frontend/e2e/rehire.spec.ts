import { expect, test } from '@playwright/test'
import { onboardWorker } from './support/onboard-worker'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// AC-26.19 (with AC-26.1, AC-26.3, AC-26.6). The activation itself goes through the admin API as in every other spec (activation.spec.ts covers the UI click).
test('AC-26.19 a rehired worker gets a new record and both records link to each other', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names and email.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const firstName = `E2E Rehire First ${suffix}`
  const secondName = `E2E Rehire Second ${suffix}`
  const workerEmail = `e2e-rehire-${suffix}@example.com`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)

  // The first employment, ended: start and complete the offboarding.
  const firstId = await onboardWorker(page, request, { name: firstName, email: workerEmail, role: 'Cleaner' })
  const offboardingDate = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10)
  await page.getByRole('button', { name: 'Start offboarding' }).click()
  const start = page.getByRole('dialog', { name: 'Start offboarding' })
  await start.getByLabel('Offboarding date').fill(offboardingDate)
  await start.getByRole('button', { name: 'Start offboarding' }).click()
  await expect(start).toBeHidden()
  await page.getByRole('button', { name: 'Complete offboarding' }).click()
  await page.getByRole('dialog', { name: 'Complete offboarding' }).getByRole('button', { name: 'Confirm completion' }).click()
  await expect(page.locator('h1 + span')).toHaveText('Inactive')

  // The same email comes back as a new candidate (AC-26.1); the candidate page names the former record.
  const secondId = await onboardWorker(page, request, { name: secondName, email: workerEmail, role: 'Cleaner' })
  expect(secondId).not.toBe(firstId)

  // AC-26.6: the new record points back, the earlier one points forward.
  await expect(page.locator('h1 + span')).toHaveText('Active')
  await page.getByRole('link', { name: 'Candidate record' }).click()
  await expect(page.getByText(`Previously employed: ${firstName}`)).toBeVisible()
  await page.goBack()
  await page.getByRole('link', { name: `Rehire of ${firstName}`, exact: true }).click()
  await expect(page).toHaveURL(new RegExp(`/employees/${firstId}$`))
  await expect(page.locator('h1 + span')).toHaveText('Inactive')
  await expect(page.getByRole('link', { name: `Rehired as ${secondName}`, exact: true })).toBeVisible()
})
