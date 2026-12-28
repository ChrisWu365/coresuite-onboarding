import { expect, test, type Page } from '@playwright/test'
import { fillNewCandidate, publishContractTemplate } from './support/candidate'
import { fillQuiz } from './support/hs-quiz'
import { signIn } from './support/sign-in'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

const card = (page: Page) => page.getByRole('region', { name: 'Set up your company' })
const dashboard = (page: Page) => page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Dashboard' }).click()

// AC-48.22 (first journey), with AC-48.1 to 48.7. It needs a company with nothing in it: the stack is new for every run, and
// the "first-run" project of playwright.config.ts (only with E2E_FRESH_STACK) runs this before any other spec adds data.
test('AC-48.22 HR of a new company follows the checklist to the first invitation', async ({ page }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  await signIn(page)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await expect(card(page).getByText('0 of 4 done', { exact: true })).toBeVisible()
  await expect(card(page).getByRole('link', { name: 'Go to candidates' })).toHaveCount(0)
  await expect(card(page).getByText('Add a contract template first: without one nobody can be invited.')).toBeVisible()

  await card(page).getByRole('link', { name: 'Go to contract templates' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Contract templates' })).toBeVisible()
  await publishContractTemplate(page)
  await dashboard(page)
  await expect(card(page).getByText('1 of 4 done', { exact: true })).toBeVisible()

  // The warning shows before there is a mandatory H&S document; an unchanged form closes without a question.
  await card(page).getByRole('link', { name: 'Go to candidates' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Candidates' })).toBeVisible()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const early = page.getByRole('dialog', { name: 'New candidate' })
  await expect(early.getByText('No mandatory H&S document is active', { exact: true })).toBeVisible()
  await early.getByRole('button', { name: 'Cancel' }).click()
  await expect(early).toBeHidden()

  await dashboard(page)
  await card(page).getByRole('link', { name: 'Go to H&S documents' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'H&S documents' })).toBeVisible()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const upload = page.getByRole('dialog', { name: 'Upload H&S document' })
  await upload.getByLabel('Title').fill(`E2E First Safety ${suffix}`)
  await upload.getByLabel('File (PDF or Word)').setInputFiles({ name: 'safety.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await fillQuiz(upload)
  await upload.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(upload).toBeHidden()
  await dashboard(page)
  await expect(card(page).getByText('2 of 4 done', { exact: true })).toBeVisible()

  await card(page).getByRole('link', { name: 'Go to sites' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Sites' })).toBeVisible()
  await page.getByRole('button', { name: 'New site' }).click()
  const site = page.getByRole('dialog', { name: 'New site' })
  await site.getByLabel('Name').fill(`E2E First Site ${suffix}`)
  await site.getByLabel('Address').fill('1 Queen Street, Auckland')
  await site.getByRole('button', { name: 'Create site' }).click()
  await expect(site).toBeHidden()
  await dashboard(page)
  await expect(card(page).getByText('3 of 4 done', { exact: true })).toBeVisible()

  await card(page).getByRole('link', { name: 'Go to candidates' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Candidates' })).toBeVisible()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const sheet = page.getByRole('dialog', { name: 'New candidate' })
  await expect(sheet.getByText(/^Checking the H&S documents/)).toBeHidden()
  await expect(sheet.getByText('No mandatory H&S document is active', { exact: true })).toHaveCount(0)
  await fillNewCandidate(sheet, { name: `E2E First ${suffix}`, email: `e2e-first-${suffix}@example.com`, role: 'Cleaner' })
  await sheet.getByRole('button', { name: 'Create candidate' }).click()
  const created = page.getByRole('dialog', { name: 'Candidate created' })
  await created.getByRole('button', { name: 'Done' }).click()

  // The card is gone once every step is done: read the fresh status before looking for it.
  const status = page.waitForResponse((response) => response.url().endsWith('/api/admin/dashboard/setup'))
  await dashboard(page)
  expect((await status).ok()).toBe(true)
  await expect(card(page)).toHaveCount(0)
})
