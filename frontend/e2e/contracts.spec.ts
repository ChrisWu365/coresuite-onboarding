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

// The stack has no mail sink (the sender always uses STARTTLS with certificate validation), so sending fails
// with the 502 and the contract stays ready to send. The signed upload is covered by integration and component tests.
test('the admin uploads a contract, the send fails without a mail server and the unsigned PDF downloads', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Contract Worker ${suffix}`
  const title = `E2E Agreement ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)

  // An employee is created by converting an approved candidate.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(candidateName)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-contract-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Site Supervisor')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await page.getByRole('link', { name: candidateName }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('link', { name: 'View employee' }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()

  // Upload the contract PDF: it is created ready to send.
  const contracts = page.getByRole('region', { name: 'Contracts' })
  await contracts.getByRole('button', { name: 'Upload contract' }).click()
  const uploadDialog = page.getByRole('dialog', { name: 'Upload contract' })
  await uploadDialog.getByLabel('Title').fill(title)
  await uploadDialog.getByLabel('PDF file').setInputFiles({ name: 'agreement.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await uploadDialog.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(uploadDialog).toBeHidden()
  const row = contracts.getByRole('row', { name: new RegExp(title) })
  await expect(row.getByText('Ready to send')).toBeVisible()

  // Sending needs a mail server, which the test stack does not have: the 502 message shows and nothing changes.
  await row.getByRole('button', { name: `Send ${title}` }).click()
  const sendDialog = page.getByRole('dialog', { name: 'Send contract' })
  await sendDialog.getByRole('button', { name: 'Send', exact: true }).click()
  await expect(sendDialog.getByRole('alert')).toContainText('The email could not be sent')
  await sendDialog.getByRole('button', { name: 'Cancel' }).click()
  await expect(sendDialog).toBeHidden()
  await expect(row.getByText('Ready to send')).toBeVisible()

  // The unsigned PDF downloads through the authenticated API.
  const download = page.waitForEvent('download')
  await row.getByRole('button', { name: `Download unsigned PDF of ${title}` }).click()
  expect((await download).suggestedFilename()).toBe('agreement.pdf')
})
