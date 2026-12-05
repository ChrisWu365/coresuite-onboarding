import { expect, test, type Browser, type Page } from '@playwright/test'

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

// The employee is a different person with no session: always a brand-new browser context.
async function newEmployeePage(browser: Browser, baseURL: string | undefined): Promise<Page> {
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  return context.newPage()
}

test('an unknown H&S link shows that it is not valid, without any sign-in', async ({ browser, baseURL }) => {
  const page = await newEmployeePage(browser, baseURL)
  try {
    await page.goto('/hs/this-token-does-not-exist')

    await expect(page.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
    await expect(page).toHaveURL(/\/hs\/this-token-does-not-exist$/)
    await expect(page.getByRole('navigation')).toBeHidden()
  } finally {
    await page.context().close()
  }
})

// Relies on scripts/e2e.mjs starting the stack with SMTP_HOST empty: assigning queues a link email, and a real send
// would issue a fresh link and invalidate the one copied below.
test('the employee acknowledges an H&S document through the link and the admin sees it', async ({ page, browser, baseURL, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2EHs Worker ${suffix}`
  const title = `E2E Fire safety ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)

  // Admin: upload the H&S document (version 1).
  await page.getByRole('navigation').getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'Upload H&S document' }).click()
  const uploadDialog = page.getByRole('dialog', { name: 'Upload H&S document' })
  await uploadDialog.getByLabel('Title').fill(title)
  await uploadDialog.getByLabel('PDF file').setInputFiles({ name: 'fire.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await uploadDialog.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(uploadDialog).toBeHidden()

  // Admin: an eligible (OnboardingInProgress) employee is a converted candidate.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(candidateName)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-hs-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Site Supervisor')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const submissionLink = createdSheet.getByLabel('Submission link')
  await expect(submissionLink).toBeVisible()
  const candidateToken = new URL(await submissionLink.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await page.getByRole('link', { name: candidateName }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  expect((await request.post(`/api/public/candidates/${candidateToken}/submit`, { data: submission })).ok()).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('link', { name: 'View employee' }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  const employeeUrl = page.url()

  // Admin: assign the document to that employee.
  await page.getByRole('navigation').getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('link', { name: title }).click()
  await page.getByRole('button', { name: 'Assign', exact: true }).click()
  const assignDialog = page.getByRole('dialog', { name: 'Assign H&S document' })
  await assignDialog.getByRole('checkbox', { name: new RegExp(candidateName) }).check()
  await assignDialog.getByRole('button', { name: 'Assign', exact: true }).click()
  await expect(assignDialog.getByRole('status')).toContainText('Assigned 1')
  await assignDialog.getByRole('button', { name: 'Close' }).click()

  // Admin: copy a new link (after the confirmation) from the employee page.
  await page.goto(employeeUrl)
  const section = page.getByRole('region', { name: 'H&S documents' })
  await expect(section.getByRole('row', { name: new RegExp(`${title}.*Pending`) })).toBeVisible()
  await section.getByRole('button', { name: 'Copy new link' }).click()
  const confirm = page.getByRole('dialog', { name: 'Copy a new link' })
  await expect(confirm).toContainText('The previous link, including any emailed one, stops working.')
  await confirm.getByRole('button', { name: 'Create new link' }).click()
  const link = await section.getByLabel('H&S link').inputValue()
  expect(new URL(link).pathname).toMatch(/^\/hs\/.{20,}$/)

  // Employee (fresh, signed-out context): sees the document, downloads the PDF, acknowledges.
  const employee = await newEmployeePage(browser, baseURL)
  try {
    await employee.goto(new URL(link).pathname)
    await expect(employee.getByRole('heading', { name: 'Hello E2EHs' })).toBeVisible()
    await expect(employee.getByText(/This link expires /)).toBeVisible()
    await expect(employee.getByRole('navigation')).toBeHidden()
    const card = employee.getByRole('listitem').filter({ hasText: title })
    await expect(card.getByText('Pending', { exact: true })).toBeVisible()

    const download = employee.waitForEvent('download')
    await card.getByRole('button', { name: 'Download PDF' }).click()
    expect((await download).suggestedFilename()).toBe(`${title} v1.pdf`)

    await card.getByRole('button', { name: 'I have read and acknowledge' }).click()
    await expect(card.getByText('Acknowledged', { exact: true })).toBeVisible()
    await expect(card.getByRole('button', { name: 'I have read and acknowledge' })).toBeHidden()

    // Reopening the link keeps the acknowledgement.
    await employee.reload()
    await expect(employee.getByRole('listitem').filter({ hasText: title }).getByText('Acknowledged', { exact: true })).toBeVisible()
  } finally {
    await employee.context().close()
  }

  // Admin: the employee page shows the acknowledgement.
  await page.reload()
  await expect(section.getByRole('row', { name: new RegExp(`${title}.*Acknowledged`) })).toBeVisible()

  // A newly copied link replaces the old one: the old link is no longer valid.
  await section.getByRole('button', { name: 'Copy new link' }).click()
  await page.getByRole('dialog', { name: 'Copy a new link' }).getByRole('button', { name: 'Create new link' }).click()
  await expect(section.getByLabel('H&S link')).not.toHaveValue(link)
  const stale = await newEmployeePage(browser, baseURL)
  try {
    await stale.goto(new URL(link).pathname)
    await expect(stale.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
  } finally {
    await stale.context().close()
  }
})
