import { readFile } from 'node:fs/promises'
import { expect, type Page } from '@playwright/test'
import { fillTemplate } from './spreadsheet'

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

/** The quickest way to active employees: imports them, each with a site, which is created when there is none of that name. */
export async function importPeople(page: Page, people: readonly { name: string; email: string; site?: string }[]) {
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('link', { name: 'Import employees' }).first().click()
  const downloading = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download template' }).click()
  const template = await readFile(await (await downloading).path())
  // Name, email, position, start date, six personal details left empty but phone, site.
  const rows = people.map(({ name, email, site = '' }) => [name, email, 'Packer', '2026-03-09', '021 555 0100', '', '', '', '', '', site])
  await page.getByLabel('Spreadsheet').setInputFiles({ name: 'our-people.xlsx', mimeType: xlsx, buffer: fillTemplate(template, rows) })
  const count = people.length === 1 ? '1 person' : `${people.length} people`
  await page.getByRole('button', { name: `Import ${count}`, exact: true }).click()
  await expect(page.getByText(`${count} imported`, { exact: true })).toBeVisible()
}
