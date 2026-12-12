import path from 'node:path'
import { expect, type APIRequestContext, type Locator, type Page } from '@playwright/test'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

/** `npm run e2e` runs from the frontend folder. */
const fixture = (name: string) => path.join(process.cwd(), 'e2e', 'fixtures', name)

/**
 * Publishes a contract template with a unique title (the invite needs an active one, and the newest one is the
 * default). Ends on the contract templates page.
 */
export async function publishContractTemplate(page: Page): Promise<string> {
  const title = `E2E Agreement ${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  await page.getByRole('complementary').getByRole('link', { name: 'Contracts' }).click()
  await expect(page.getByRole('heading', { name: 'Contract templates' })).toBeVisible()
  await page.getByRole('banner').getByRole('button', { name: 'Upload template' }).click()
  const sheet = page.getByRole('dialog', { name: 'Upload template' })
  await sheet.getByLabel('Title').fill(title)
  await sheet.getByLabel('Word file (.docx)').setInputFiles(fixture('contract-template.docx'))
  await sheet.getByRole('button', { name: 'Publish' }).click()
  await expect(sheet).toBeHidden()
  return title
}

/** A start date two weeks ahead, always valid for the invite (it must be today or later in New Zealand). */
const startDateInTwoWeeks = () => new Date(Date.now() + 14 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10)

/**
 * Fills the "New candidate" sheet: the invite needs a preferred name, email, job role, pay rate (NZD per hour) and a
 * start date; the contract template stays on its default (the most recently changed). `review` turns on the
 * review before the agreement is generated.
 */
export async function fillNewCandidate(
  sheet: Locator,
  invite: { name: string; email: string; role: string; payRate?: string; review?: boolean },
) {
  await sheet.getByLabel('Preferred name').fill(invite.name)
  await sheet.getByLabel('Email', { exact: true }).fill(invite.email)
  await sheet.getByLabel('Job role').fill(invite.role)
  await sheet.getByLabel('Pay rate (NZD per hour)').fill(invite.payRate ?? '28.50')
  await sheet.getByLabel('Start date').fill(startDateInTwoWeeks())
  await expect(sheet.getByLabel('Contract template')).toBeVisible()
  if (invite.review) await sheet.getByLabel('Review the details before the agreement is generated').check()
}

/**
 * The candidate's four wizard steps and the right-to-work proof, all through the public API (the portal UI has its own
 * spec, `apply.spec.ts`). Every call must succeed. The submit is left to the caller.
 */
export async function completeSteps(request: APIRequestContext, token: string) {
  const base = `/api/public/candidates/${token}`
  const noIssue = { yes: false, details: null }
  const fine = { yes: true, details: null }
  const steps: [string, object][] = [
    ['identity', { legalFirstName: 'Ada', legalMiddleName: null, legalLastName: 'Lovelace', dateOfBirth: '1990-04-02', address: '1 Queen Street, Auckland', phone: '021 555 0100', emergencyContactName: 'Charles Babbage', emergencyContactRelationship: 'Friend', emergencyContactPhone: '021 555 0199' }],
    ['right-to-work', { status: 'NzCitizen', visaExpiryDate: null }],
    ['tax-and-bank', { irdNumber: '49091850', taxCode: 'M', kiwiSaverStatus: 'OptOut', kiwiSaverRate: null, bankAccount: '12-3456-7890123-00' }],
    ['health', { communicableIllness: noIssue, skinCondition: noIssue, allergies: noIssue, chillerFitness: fine, manualLifting: fine }],
  ]
  // The status is part of the message: a failed step then says whether it was a 429, a 400 or a 5xx.
  for (const [step, data] of steps) {
    const response = await request.put(`${base}/${step}`, { data })
    expect(response.ok(), `PUT ${step} answered ${response.status()}`).toBe(true)
  }
  const proof = { name: 'passport.pdf', mimeType: 'application/pdf', buffer: pdfBytes }
  const upload = await request.post(`${base}/documents`, { multipart: { documentTypeId: '8', file: proof } })
  expect(upload.ok(), `POST documents answered ${upload.status()}`).toBe(true)
}

/** The steps of `completeSteps`, then the submit. */
export async function completeAndSubmit(request: APIRequestContext, token: string) {
  await completeSteps(request, token)
  const submit = await request.post(`/api/public/candidates/${token}/submit`)
  expect(submit.ok(), `POST submit answered ${submit.status()}`).toBe(true)
}

/** The admin's "Approve & Generate Contract" on a candidate in review, keeping the pay rate; ends with the agreement generated. */
export async function approveAndGenerate(page: Page) {
  await page.getByRole('button', { name: 'Approve & Generate Contract' }).click()
  await page.getByRole('dialog', { name: 'Approve & Generate Contract' }).getByRole('button', { name: 'Approve & Generate Contract' }).click()
  // No email goes out on the E2E stack, so the new link is shown to copy; the converter can take a few seconds.
  const generated = page.getByRole('dialog', { name: 'Agreement generated' })
  await expect(generated.getByLabel('Submission link')).toBeVisible({ timeout: 60_000 })
  await generated.getByRole('button', { name: 'Done' }).click()
}
