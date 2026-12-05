import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

const submission = {
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street, Auckland',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
}

test('the admin starts and completes the offboarding of an employee', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Offboarding Worker ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)

  // An employee is created by converting an approved candidate.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(candidateName)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-offboarding-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Cleaner')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await page.getByRole('link', { name: candidateName }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('link', { name: 'View employee' }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  await expect(page.getByText('Onboarding in progress', { exact: true })).toBeVisible()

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

  await page.getByRole('navigation').getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('button', { name: 'Inactive', exact: true }).click()
  await expect(page.getByRole('link', { name: candidateName })).toBeVisible()
})
