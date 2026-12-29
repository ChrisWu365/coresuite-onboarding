import { readFile, writeFile } from 'node:fs/promises'
import { expect, test, type Locator } from '@playwright/test'
import { showAllHistory } from './support/history'
import { signIn } from './support/sign-in'
import { fillTemplate } from './support/spreadsheet'

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

test('AC-54.32 the admin downloads the template, fixes an error, imports a worker and finds them with their site', async ({ page }, testInfo) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Import ${suffix}`
  const site = `E2E Import Site ${suffix}`
  // In the template's column order: name, email, position, start date, six personal details left empty but phone, site.
  const person = (startDate: string) => [name, `e2e-import-${suffix}@example.com`, 'Packer', startDate, '021 555 0100', '', '', '', '', '', site]

  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Employees' }).click()
  // The header has the link; an empty list repeats it.
  await page.getByRole('link', { name: 'Import employees' }).first().click()
  await expect(page.getByRole('heading', { level: 1, name: 'Import employees' })).toBeVisible()

  const downloading = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download template' }).click()
  const template = await readFile(await (await downloading).path())

  const upload = (buffer: Buffer) => page.getByLabel('Spreadsheet').setInputFiles({ name: 'our-people.xlsx', mimeType: xlsx, buffer })
  // AC-54.5: a refused file is corrected on disk and chosen again under the same path, through the real file chooser:
  // Chromium fires nothing for a path the field still holds.
  const path = testInfo.outputPath('our-people.xlsx')
  const chooseThrough = async (control: Locator, content: Buffer | string) => {
    await writeFile(path, content)
    const choosing = page.waitForEvent('filechooser')
    await control.click()
    await (await choosing).setFiles(path)
  }
  await chooseThrough(page.getByText('or drag it here'), 'not a spreadsheet')
  await expect(page.getByLabel('Spreadsheet')).toHaveAttribute('aria-invalid', 'true')
  await chooseThrough(page.getByRole('button', { name: 'Replace' }), fillTemplate(template, [person('soon')]))

  await expect(page.getByRole('alert').filter({ hasText: '1 row needs fixing before you can import' })).toBeVisible()
  const row = page.getByRole('row', { name: new RegExp(name) })
  await expect(row).toContainText('Start date:')
  await expect(row.getByRole('cell').first()).toHaveText('2')
  await expect(page.getByRole('button', { name: /^Import \d/ })).toHaveCount(0)

  await page.getByRole('button', { name: 'Upload corrected file' }).click()
  await upload(fillTemplate(template, [person('2026-03-09')]))
  await page.getByRole('button', { name: 'Import 1 person', exact: true }).click()
  await expect(page.getByText('1 person imported', { exact: true })).toBeVisible()

  await page.getByRole('link', { name: 'Open employees' }).click()
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(name)
  await page.getByRole('link', { name, exact: true }).click()

  const header = page.locator('[data-slot="card"]').filter({ has: page.getByRole('heading', { level: 1, name }) })
  await expect(header.getByText('Imported from a spreadsheet', { exact: true })).toBeVisible()
  await expect(header.getByText(site, { exact: true })).toBeVisible()
  await showAllHistory(page)
  const history = page.getByRole('list', { name: 'History' })
  await expect(history.getByText('Imported from a spreadsheet', { exact: true })).toBeVisible()
  await expect(history.getByText(`Site: ${site}`, { exact: true })).toBeVisible()
  await expect(page.getByText('No payroll or right-to-work details were recorded for this employee.')).toBeVisible()
})
