import { expect, test } from '@playwright/test'
import { onboardWorker } from './support/onboard-worker'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// The page formats dates with this formatter (`formatDate`); using it here keeps the text in step with the installed ICU data.
const pageDate = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', dateStyle: 'medium' })

// A day next week as ISO (for the input) and as the page shows it. A week keeps the date clear of today in every time zone the runner may use.
function nextWeek() {
  const day = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000)
  return { iso: day.toISOString().slice(0, 10), shown: pageDate.format(day) }
}

test('AC-27.2 the admin ends an assignment next week and the site page still lists it as active with its end date', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const workerName = `E2E Worker ${suffix}`
  const site = `E2E Site ${suffix}`
  const end = nextWeek()

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)

  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(site)
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()

  await onboardWorker(page, request, { name: workerName, email: `e2e-${suffix}@example.com`, role: 'Site Supervisor' })
  // The activated employee carries the candidate's future start date; clear it so the past assignment start below is valid.
  await page.getByRole('button', { name: 'Edit profile' }).click()
  const editSheet = page.getByRole('dialog', { name: 'Edit profile' })
  await editSheet.getByLabel('Start date (optional)').fill('')
  await editSheet.getByRole('button', { name: 'Save changes' }).click()
  await expect(editSheet).toBeHidden()

  await page.getByRole('button', { name: 'Assign to a site' }).click()
  const assignDialog = page.getByRole('dialog', { name: 'Assign to a site' })
  await assignDialog.getByLabel('Site', { exact: true }).selectOption({ label: site })
  await assignDialog.getByLabel('Start date').fill('2026-01-05')
  await assignDialog.getByRole('button', { name: 'Assign', exact: true }).click()
  await expect(assignDialog).toBeHidden()

  // End it next week: it stays active until then.
  await page.getByRole('button', { name: `End assignment at ${site}`, exact: true }).click()
  const endDialog = page.getByRole('dialog', { name: 'End assignment' })
  await endDialog.getByLabel('End date').fill(end.iso)
  await endDialog.getByRole('button', { name: 'End assignment', exact: true }).click()
  await expect(endDialog).toBeHidden()
  const employeeRow = page.getByRole('row', { name: new RegExp(site) })
  await expect(employeeRow.getByText('Active', { exact: true })).toBeVisible()
  await expect(employeeRow.getByText(`Ends ${end.shown}`, { exact: true })).toBeVisible()

  // The site page lists it as active with the same end date, and End is still offered.
  await employeeRow.getByRole('link', { name: site, exact: true }).click()
  await expect(page.getByRole('heading', { name: site })).toBeVisible()
  const siteRow = page.getByRole('row', { name: new RegExp(workerName) })
  await expect(siteRow.getByText('Active', { exact: true })).toBeVisible()
  await expect(siteRow.getByText(`Ends ${end.shown}`, { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: `End assignment of ${workerName}` })).toBeVisible()
})
