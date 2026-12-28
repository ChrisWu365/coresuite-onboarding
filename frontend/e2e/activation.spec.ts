import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { fillQuiz } from './support/hs-quiz'
import { reachReadyForActivation } from './support/onboard-worker'
import { signIn } from './support/sign-in'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

// AC-17.16 (with AC-17.1, AC-17.2, AC-17.15, AC-17.15a). Needs the Gotenberg converter of the E2E stack (the agreement is generated from the template).
test('AC-17.16 the candidate completes the portal, the admin finds them in the activation queue and activates them', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Activation Worker ${suffix}`

  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)

  // A mandatory H&S document with a quiz is locked to the candidate at the invite (AC-15.7: a mandatory document needs a quiz).
  const title = `E2E Activation Safety ${suffix}`
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const upload = page.getByRole('dialog', { name: 'Upload H&S document' })
  await upload.getByLabel('Title').fill(title)
  await upload.getByLabel('File (PDF or Word)').setInputFiles({ name: 'safety.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await fillQuiz(upload)
  await upload.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(upload).toBeHidden()

  // The candidate: details, signature and induction through the public API (the portal UI has its own specs).
  await reachReadyForActivation(page, request, { name, email: `e2e-activation-${suffix}@example.com`, role: 'Cleaner' })

  // AC-17.1 / AC-23.3: the dashboard's "Ready to activate" item opens the candidates ready for activation (it names only the oldest three).
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Dashboard' }).click()
  // A fresh load, so the count read below is not a cached one from the first visit.
  await page.reload()
  const ready = page.getByRole('region', { name: 'Onboarding' }).getByRole('link', { name: /Ready to activate/ })
  const count = Number(await ready.locator('[data-slot="task-count"]').innerText())
  await ready.click()
  // AC-47.4 / AC-47.5: with one person the item opens them; with more (left by other runs), the list of those people.
  if (count === 1) {
    await expect(page).toHaveURL(/\/app\/candidates\/[0-9a-f-]{36}$/)
  } else {
    await expect(page).toHaveURL(/\/app\/candidates\?status=ReadyForActivation$/)
    await page.getByRole('link', { name }).click()
  }
  // Ours, before anything is done to them.
  await expect(page.getByRole('heading', { name })).toBeVisible()

  // AC-17.2: what HR verifies is on the page, with the signed PDFs, and the confirmation names the action.
  await expect(page.locator('h1 + span')).toHaveText('Ready for activation')
  await page.getByRole('region', { name: 'Tax and bank' }).getByRole('button', { name: 'Show tax and bank details' }).click() // AC-28.5
  await expect(page.getByText('049091850', { exact: true })).toBeVisible()
  await expect(page.getByText('12-3456-7890123-000', { exact: true })).toBeVisible()
  const [signedPdf] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('region', { name: 'Signature' }).getByRole('button', { name: 'Download signed agreement PDF' }).click(),
  ])
  expect((await readFile(await signedPdf.path())).subarray(0, 5).toString()).toBe('%PDF-')
  const [acknowledgementPdf] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('region', { name: 'H&S induction' }).getByRole('button', { name: 'Download H&S acknowledgement PDF' }).click(),
  ])
  expect((await readFile(await acknowledgementPdf.path())).subarray(0, 5).toString()).toBe('%PDF-')
  await page.getByRole('button', { name: 'Activate worker' }).click()
  const dialog = page.getByRole('dialog', { name: 'Activate worker' })
  await expect(dialog).toContainText(name)
  await dialog.getByRole('button', { name: 'Activate worker' }).click()

  // AC-17.3 / AC-17.15: the employee page opens, Active, with the copied payroll details and the signed contract.
  await expect(page).toHaveURL(/\/app\/employees\//)
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.locator('h1 + span')).toHaveText('Active')
  const payroll = page.getByRole('region', { name: 'Payroll & right to work' })
  await expect(payroll.getByText('New Zealand citizen')).toBeVisible()
  await payroll.getByRole('button', { name: 'Show tax and bank details' }).click() // AC-28.5
  await expect(payroll.getByText('049091850', { exact: true })).toBeVisible()
  await expect(payroll.getByText('12-3456-7890123-000', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: /^Activate/ })).toBeHidden() // AC-17.13
  const contracts = page.getByRole('region', { name: 'Contracts' })
  await expect(contracts.getByText('Signed', { exact: true }).first()).toBeVisible()
  // Regression guard: the signed row fits the card, so the signed PDF is not hidden behind a horizontal scrollbar.
  await contracts.scrollIntoViewIfNeeded()
  await expect(contracts.getByRole('button', { name: /^Download signed PDF of / }).first()).toBeInViewport()

  // AC-17.4: the onboarding H&S results are Acknowledged rows (no row stays Pending for what the candidate completed).
  const hs = page.getByRole('region', { name: 'H&S documents' })
  await expect(hs.getByRole('row', { name: new RegExp(`${title}.*Acknowledged`) })).toBeVisible()

  // AC-17.15: the candidate page shows Activated with a link to the employee.
  await page.getByRole('link', { name: 'Candidate record' }).click()
  await expect(page.getByText('Activated', { exact: true })).toBeVisible()
  await expect(page.getByRole('link', { name: 'View employee' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Activate worker' })).toBeHidden()
})
