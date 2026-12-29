import { readFile } from 'node:fs/promises'
import { expect, test, type Page } from '@playwright/test'
import { signIn } from './support/sign-in'
import { fillTemplate } from './support/spreadsheet'

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

/** The calendar day in New Zealand `days` from now, as a date field takes it. */
const nzDay = (days: number) =>
  new Intl.DateTimeFormat('en-CA', { timeZone: 'Pacific/Auckland' }).format(new Date(Date.now() + days * 86_400_000))

async function importPerson(page: Page, name: string, email: string) {
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('link', { name: 'Import employees' }).first().click()
  const downloading = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download template' }).click()
  const template = await readFile(await (await downloading).path())
  // Name, email, position, start date, six personal details left empty but phone, no site.
  const person = [name, email, 'Packer', '2026-03-09', '021 555 0100', '', '', '', '', '', '']
  await page.getByLabel('Spreadsheet').setInputFiles({ name: 'our-people.xlsx', mimeType: xlsx, buffer: fillTemplate(template, [person]) })
  await page.getByRole('button', { name: 'Import 1 person', exact: true }).click()
  await expect(page.getByText('1 person imported', { exact: true })).toBeVisible()
}

/** Opens a list filtered by a dashboard task, the way its task links to it. */
async function openList(page: Page, task: string, name: string) {
  await page.goto(`/app/employees?task=${task}`)
  await expect(page.getByRole('status').filter({ hasText: name })).toBeVisible()
}

async function recordVisa(page: Page, expiry: string) {
  const card = page.getByRole('region', { name: 'Payroll & right to work' })
  await card.getByRole('button', { name: 'Edit right to work' }).click()
  const dialog = page.getByRole('dialog', { name: 'Edit right to work' })
  await dialog.getByLabel('Right to work status').selectOption({ label: 'Work visa' })
  await dialog.getByLabel('Visa expiry date').fill(expiry)
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(dialog).toBeHidden()
  await expect(card.getByText(`•• ••• ${expiry.slice(0, 4)}`)).toBeVisible()
}

test('AC-56.20 HR records the right to work of an imported employee, is warned about the visa and records the renewal', async ({ page }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Visa ${suffix}`
  await signIn(page)
  await importPerson(page, name, `e2e-visa-${suffix}@example.com`)

  await page.getByRole('link', { name: 'See who is missing' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Right to work not recorded' })).toBeVisible()
  // The search box keeps the list short enough to hold the new person, whatever earlier runs left.
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(name)
  await page.getByRole('link', { name, exact: true }).click()
  const card = page.getByRole('region', { name: 'Payroll & right to work' })
  await expect(card.getByText('Not recorded', { exact: true })).toBeVisible()
  await recordVisa(page, nzDay(30))
  await expect(card.getByText('Expires soon', { exact: true })).toBeVisible()
  const employeeUrl = page.url()

  await openList(page, 'visa-expires-soon', 'Visa expires within 90 days')
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(name)
  await expect(page.getByRole('link', { name, exact: true })).toBeVisible()

  await page.goto(employeeUrl)
  await recordVisa(page, nzDay(800))
  await expect(card.getByText('Expires soon', { exact: true })).toHaveCount(0)

  await openList(page, 'visa-expires-soon', 'Visa expires within 90 days')
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(name)
  // The count in the filter bar shows the search has answered before the absence is checked.
  await expect(page.getByRole('status').filter({ hasText: 'Visa expires within 90 days · 0' })).toBeVisible()
  await expect(page.getByRole('link', { name, exact: true })).toHaveCount(0)
})
