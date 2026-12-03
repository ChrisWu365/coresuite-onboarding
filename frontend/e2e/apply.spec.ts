import { expect, test, type Browser, type Page } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

// The candidate is a different person with no session: always a brand-new browser context.
async function newCandidatePage(browser: Browser, baseURL: string | undefined): Promise<Page> {
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  return context.newPage()
}

// Labels are substrings by default: "Phone" would also match "Emergency contact phone".
const field = (page: Page, label: string) => page.getByLabel(label, { exact: true })

async function fillDetails(page: Page, address: string) {
  await field(page, 'Date of birth').fill('1990-04-02')
  await field(page, 'Phone').fill('021 555 0100')
  await field(page, 'Address').fill(address)
  await field(page, 'Emergency contact name').fill('Charles Babbage')
  await field(page, 'Emergency contact phone').fill('021 555 0199')
  await field(page, 'Emergency contact relationship').fill('Friend')
}

test('an unknown link shows that it is not valid, without any sign-in', async ({ browser, baseURL }) => {
  const page = await newCandidatePage(browser, baseURL)
  try {
    await page.goto('/apply/this-token-does-not-exist')

    await expect(page.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
    await expect(page).toHaveURL(/\/apply\/this-token-does-not-exist$/)
    await expect(page.getByRole('navigation')).toBeHidden()
  } finally {
    await page.context().close()
  }
})

test('the candidate submits through the portal, the admin reviews and converts', async ({ page, browser, baseURL }) => {
  // The database is shared and never reset: every run needs its own candidate.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Portal ${suffix}`

  // Admin: sign in and create the candidate; the link is shown once.
  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(name)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-portal-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Site Supervisor')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  // The sheet title changes on success, so the dialog's accessible name changes with it.
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = await createdSheet.getByLabel('Submission link').inputValue()
  expect(new URL(link).pathname).toMatch(/^\/apply\/.{20,}$/)
  await createdSheet.getByRole('button', { name: 'Done' }).click()

  // Candidate (fresh, signed-out context): sees the form, uploads a PDF, submits.
  const candidate = await newCandidatePage(browser, baseURL)
  try {
    await candidate.goto(new URL(link).pathname)
    await expect(candidate.getByRole('heading', { name: 'Complete your details' })).toBeVisible()
    await expect(candidate.getByText(name, { exact: true })).toBeVisible()
    await expect(candidate.getByText('Site Supervisor', { exact: true })).toBeVisible()
    await expect(candidate.getByText(/This link expires /)).toBeVisible()
    await candidate.getByLabel('Document type').selectOption({ label: 'ID documents' })
    await candidate.getByLabel('PDF file').setInputFiles({ name: 'passport.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
    await candidate.getByRole('button', { name: 'Upload', exact: true }).click()
    const documentRow = candidate.getByRole('row', { name: /passport\.pdf/ })
    await expect(documentRow).toBeVisible()
    await expect(documentRow.getByText('ID documents')).toBeVisible()
    await expect(candidate.getByRole('button', { name: /Download/ })).toBeHidden()

    await candidate.getByRole('button', { name: 'Submit my details' }).click()
    await expect(candidate.getByText('Date of birth is required.')).toBeVisible()
    await fillDetails(candidate, '1 Queen Street, Auckland')
    await candidate.getByRole('button', { name: 'Submit my details' }).click()
    await expect(candidate.getByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeVisible()
    await expect(field(candidate, 'Phone')).toBeHidden()

    // Reopening the link: the details are locked.
    await candidate.reload()
    await expect(candidate.getByRole('heading', { name: 'Your details have already been submitted' })).toBeVisible()

    // Admin: start review, ask for changes with a reason.
    await page.getByRole('link', { name }).click()
    await expect(page.getByRole('heading', { name })).toBeVisible()
    await page.getByRole('button', { name: 'Start review' }).click()
    await page.getByRole('button', { name: 'Request changes' }).click()
    const reasonDialog = page.getByRole('dialog', { name: 'Request changes' })
    await reasonDialog.getByLabel('Reason').fill('Please double-check the address')
    await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
    await expect(reasonDialog).toBeHidden()
    await expect(page.getByRole('note')).toHaveText('Review note: Please double-check the address')

    // Candidate: the same link works again, with the note and the saved values; resubmits.
    await candidate.reload()
    await expect(candidate.getByRole('note')).toContainText('Please double-check the address')
    await expect(field(candidate, 'Phone')).toHaveValue('021 555 0100')
    await expect(field(candidate, 'Address')).toHaveValue('1 Queen Street, Auckland')
    await expect(field(candidate, 'Date of birth')).toHaveValue('1990-04-02')
    await expect(field(candidate, 'Emergency contact name')).toHaveValue('Charles Babbage')
    await expect(candidate.getByRole('row', { name: /passport\.pdf/ })).toBeVisible()
    await field(candidate, 'Address').fill('2 Queen Street, Auckland')
    await candidate.getByRole('button', { name: 'Submit my details' }).click()
    await expect(candidate.getByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeVisible()
  } finally {
    await candidate.context().close()
  }

  // Admin: review again, approve, convert.
  await page.reload()
  await expect(page.getByText('2 Queen Street, Auckland')).toBeVisible()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await expect(page.getByText('This candidate is now an employee')).toBeVisible()

  // The history lists every step, oldest first.
  const steps = page.getByRole('list', { name: 'History' }).getByRole('listitem')
  await expect(steps).toHaveCount(9)
  const expectedSteps = [
    'Candidate created',
    'Document uploaded',
    'Submitted by the candidate',
    'Review started',
    'Changes requested',
    'Submitted by the candidate',
    'Review started',
    'Approved',
    'Converted to employee',
  ]
  for (const [index, title] of expectedSteps.entries()) {
    await expect(steps.nth(index)).toContainText(title)
  }
})
