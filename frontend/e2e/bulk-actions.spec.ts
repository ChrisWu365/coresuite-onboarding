import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { signIn } from './support/sign-in'
import { fillTemplate } from './support/spreadsheet'

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

test('AC-53.2 AC-53.7 AC-53.8 AC-53.14 AC-53.16 AC-53.22 the admin selects imported people and assigns a site and an H&S document', async ({ page }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const names = [`E2E Bulk One ${suffix}`, `E2E Bulk Two ${suffix}`]
  const site = `E2E Bulk Site ${suffix}`
  const title = `E2E Bulk Document ${suffix}`
  // In the template's column order; no site, so the bulk action is what gives them one.
  const person = (name: string, n: number) => [name, `e2e-bulk-${n}-${suffix}@example.com`, 'Packer', '2026-03-09', '021 555 0100', '', '', '', '', '', '']

  await signIn(page)
  const nav = page.getByRole('navigation', { name: 'Main' })

  await nav.getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(site)
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()

  // Not mandatory, so that the onboarding of the other specs does not get one more document.
  await nav.getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const upload = page.getByRole('dialog', { name: 'Upload H&S document' })
  await upload.getByLabel('Title').fill(title)
  await upload.getByLabel('File (PDF or Word)').setInputFiles({ name: 'bulk.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await upload.locator('#hs-mandatory').uncheck()
  await upload.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(upload).toBeHidden()

  await nav.getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('link', { name: 'Import employees' }).first().click()
  const downloading = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download template' }).click()
  const template = await readFile(await (await downloading).path())
  await page.getByLabel('Spreadsheet').setInputFiles({ name: 'bulk-people.xlsx', mimeType: xlsx, buffer: fillTemplate(template, names.map(person)) })
  await page.getByRole('button', { name: 'Import 2 people', exact: true }).click()
  await expect(page.getByText('2 people imported', { exact: true })).toBeVisible()
  await page.getByRole('link', { name: 'Select people in the employee list' }).click()

  await page.getByRole('searchbox', { name: 'Search employees' }).fill(suffix)
  await expect(page.getByRole('link', { name: /^E2E Bulk (One|Two) / })).toHaveCount(2)
  await page.getByRole('checkbox', { name: 'Select everyone on this page' }).check()
  const bar = page.getByRole('region', { name: 'Selection' })
  await expect(bar.getByRole('status')).toHaveText('2 people selected')

  await bar.getByRole('button', { name: 'Assign to a site' }).click()
  const assignSite = page.getByRole('dialog', { name: 'Assign to a site' })
  await assignSite.getByLabel('Site', { exact: true }).selectOption({ label: site })
  await assignSite.getByRole('button', { name: 'Check', exact: true }).click()
  await expect(assignSite.getByRole('status')).toContainText(`2 people will be assigned to ${site}.`)
  await assignSite.getByRole('button', { name: 'Assign 2 people' }).click()
  await expect(assignSite.getByRole('status')).toContainText(`2 people assigned to ${site}.`)
  await assignSite.getByRole('button', { name: 'Done' }).click()
  for (const name of names) await expect(page.getByRole('row', { name: new RegExp(name) })).toContainText(site)

  // The selection is still there for the next action.
  await expect(bar.getByRole('status')).toHaveText('2 people selected')
  await bar.getByRole('button', { name: 'Assign H&S documents' }).click()
  const assignDocuments = page.getByRole('dialog', { name: 'Assign H&S documents' })
  await assignDocuments.getByRole('checkbox', { name: title }).check()
  await assignDocuments.getByRole('button', { name: 'Check', exact: true }).click()
  await expect(assignDocuments.getByRole('status')).toContainText('2 people will get 1 document they do not have yet.')
  await expect(assignDocuments.getByRole('status')).toContainText('2 people get one email with a link.')
  await assignDocuments.getByRole('button', { name: 'Assign to 2 people' }).click()
  await expect(assignDocuments.getByRole('status')).toContainText('2 people assigned.')
  await assignDocuments.getByRole('button', { name: 'Done' }).click()

  await bar.getByRole('button', { name: 'Clear' }).click()
  await expect(bar).toBeHidden()

  await page.getByRole('link', { name: names[0], exact: true }).click()
  await expect(page.getByRole('region', { name: 'H&S documents' }).getByRole('row', { name: new RegExp(`${title}.*Pending`) })).toBeVisible()
})
