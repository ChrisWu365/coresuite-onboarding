import { expect, type APIRequestContext, type Locator } from '@playwright/test'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

/** Fills the "New candidate" sheet: the invite needs a preferred name, email, job role and a pay rate (NZD per hour). */
export async function fillNewCandidate(sheet: Locator, invite: { name: string; email: string; role: string; payRate?: string }) {
  await sheet.getByLabel('Preferred name').fill(invite.name)
  await sheet.getByLabel('Email', { exact: true }).fill(invite.email)
  await sheet.getByLabel('Job role').fill(invite.role)
  await sheet.getByLabel('Pay rate (NZD per hour)').fill(invite.payRate ?? '28.50')
}

/**
 * The candidate's four wizard steps, the right-to-work proof and the submit, all through the public API (the portal UI
 * has its own spec, `apply.spec.ts`). Every call must succeed.
 */
export async function completeAndSubmit(request: APIRequestContext, token: string) {
  const base = `/api/public/candidates/${token}`
  const noIssue = { yes: false, details: null }
  const fine = { yes: true, details: null }
  const steps: [string, object][] = [
    ['identity', { legalFirstName: 'Ada', legalMiddleName: null, legalLastName: 'Lovelace', dateOfBirth: '1990-04-02', address: '1 Queen Street, Auckland', phone: '021 555 0100', emergencyContactName: 'Charles Babbage', emergencyContactRelationship: 'Friend', emergencyContactPhone: '021 555 0199' }],
    ['right-to-work', { status: 'NzCitizen', visaExpiryDate: null }],
    ['tax-and-bank', { irdNumber: '49091850', taxCode: 'M', kiwiSaverStatus: 'OptOut', kiwiSaverRate: null, bankAccount: '12-3456-7890123-00' }],
    ['health', { communicableIllness: noIssue, skinCondition: noIssue, allergies: noIssue, chillerFitness: fine, manualLifting: fine }],
  ]
  for (const [step, data] of steps) expect((await request.put(`${base}/${step}`, { data })).ok()).toBe(true)
  const proof = { name: 'passport.pdf', mimeType: 'application/pdf', buffer: pdfBytes }
  const upload = await request.post(`${base}/documents`, { multipart: { documentTypeId: '8', file: proof } })
  expect(upload.ok()).toBe(true)
  expect((await request.post(`${base}/submit`)).ok()).toBe(true)
}
