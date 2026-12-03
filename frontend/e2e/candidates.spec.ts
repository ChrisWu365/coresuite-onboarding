import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

const submission = {
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street, Auckland',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
}

test('the admin takes a candidate from creation to an employee', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own candidate.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Candidate ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)

  // Create: the link is shown once, with its expiry.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await expect(page.getByRole('heading', { name: 'Candidates' })).toBeVisible()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(name)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Site Supervisor')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()

  // The sheet title changes on success, so the dialog's accessible name changes with it.
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  await expect(createdSheet.getByText(/^Expires /)).toBeVisible()
  await expect(createdSheet.getByText('This link cannot be shown again', { exact: false })).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  expect(token.length).toBeGreaterThan(20)
  await createdSheet.getByRole('button', { name: 'Done' }).click()

  // The candidate fills in the form through the public API (the portal UI comes in a later cycle).
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Regenerate link' })).toBeVisible()
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)

  // Review: start, ask for changes (reason required).
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Request changes' }).click()
  const reasonDialog = page.getByRole('dialog', { name: 'Request changes' })
  await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
  await expect(reasonDialog.getByText('Reason is required.')).toBeVisible()
  await reasonDialog.getByLabel('Reason').fill('Please double-check the address')
  await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
  await expect(reasonDialog).toBeHidden()
  await expect(page.getByRole('note')).toHaveText('Review note: Please double-check the address')
  await expect(page.getByRole('button', { name: 'Start review' })).toBeHidden()

  // The candidate resubmits with the same link; the admin reviews again and approves.
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await expect(page.getByRole('button', { name: 'Convert to employee' })).toBeVisible()

  // Upload a PDF, then download it under its original name.
  await page.getByLabel('Document type').selectOption({ label: 'Qualifications' })
  await page.getByLabel('PDF file').setInputFiles({ name: 'certificate.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await page.getByRole('button', { name: 'Upload' }).click()
  const documentRow = page.getByRole('row', { name: /certificate\.pdf/ })
  await expect(documentRow).toBeVisible()
  await expect(documentRow.getByText('Qualifications')).toBeVisible()
  const [download] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('button', { name: 'Download certificate.pdf' }).click(),
  ])
  expect(download.suggestedFilename()).toBe('certificate.pdf')

  // Convert: confirmation first, then the converted state with nothing left to do.
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await expect(page.getByText('This candidate is now an employee')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Convert to employee' })).toBeHidden()
  await expect(page.getByRole('button', { name: 'Upload' })).toBeHidden()

  // The history lists every step, oldest first.
  const steps = page.getByRole('list', { name: 'History' }).getByRole('listitem')
  await expect(steps).toHaveCount(9)
  const expectedSteps = [
    'Candidate created',
    'Submitted by the candidate',
    'Review started',
    'Changes requested',
    'Submitted by the candidate',
    'Review started',
    'Approved',
    'Document uploaded',
    'Converted to employee',
  ]
  for (const [index, title] of expectedSteps.entries()) {
    await expect(steps.nth(index)).toContainText(title)
  }
})
