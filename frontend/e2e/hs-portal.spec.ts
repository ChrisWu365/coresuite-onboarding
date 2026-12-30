import { expect, test, type Browser, type Page } from '@playwright/test'
import { fillQuiz } from './support/hs-quiz'
import { linkIn, waitForEmail } from './support/mailbox'
import { onboardWorker } from './support/onboard-worker'
import { signIn } from './support/sign-in'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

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
    // AC-25.1: the portal frame.
    await expect(page.getByRole('banner').getByText('Secure link')).toBeVisible()
  } finally {
    await page.context().close()
  }
})

// Assigning queues an email with a link of its own. The link copied afterwards replaces it, so the email is awaited first.
test('AC-64.11 the employee acknowledges an H&S document through the link and the admin sees it', async ({ page, browser, baseURL, request }) => {
  test.slow() // a whole onboarding, then the outbox, which looks for work every 5 seconds
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2EHs Worker ${suffix}`
  const title = `E2E Fire safety ${suffix}`
  const email = `e2e-hs-${suffix}@example.com`

  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)

  // Admin: an eligible employee exists only through the activation. The worker is onboarded before the document exists, so the
  // document is not among the H&S results moved at activation (AC-17.4) and is still Pending for them.
  await onboardWorker(page, request, { name: candidateName, email, role: 'Site Supervisor' })
  const employeeUrl = page.url()

  // Admin: upload the H&S document (version 1).
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const uploadDialog = page.getByRole('dialog', { name: 'Upload H&S document' })
  await uploadDialog.getByLabel('Title').fill(title)
  await uploadDialog.getByLabel('File (PDF or Word)').setInputFiles({ name: 'fire.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await fillQuiz(uploadDialog) // a mandatory document needs a quiz (AC-15.7)
  await uploadDialog.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(uploadDialog).toBeHidden()

  // Admin: assign the document to that employee.
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('link', { name: title }).click()
  await page.getByRole('button', { name: 'Assign', exact: true }).click()
  const assignDialog = page.getByRole('dialog', { name: 'Assign H&S document' })
  await assignDialog.getByRole('checkbox', { name: new RegExp(candidateName) }).check()
  await assignDialog.getByRole('button', { name: 'Assign', exact: true }).click()
  await expect(assignDialog.getByRole('status')).toContainText('Assigned 1')
  await assignDialog.getByRole('button', { name: 'Close' }).click()

  // AC-64.11: the emailed link opens the documents.
  const mailedLink = linkIn(await waitForEmail(email, 'Your health and safety documents'))
  const byEmail = await newEmployeePage(browser, baseURL)
  try {
    // The outbox stores the link only after the provider took the email, so for a moment the email is there and its link is not valid.
    await expect(async () => {
      await byEmail.goto(mailedLink)
      await expect(byEmail.getByRole('listitem').filter({ hasText: title }).getByText('Pending', { exact: true })).toBeVisible({ timeout: 2_000 })
    }).toPass({ timeout: 15_000 })
  } finally {
    await byEmail.context().close()
  }

  // Admin: copy a new link (after the confirmation) from the employee page.
  await page.goto(employeeUrl)
  const section = page.getByRole('region', { name: 'H&S documents' })
  await expect(section.getByRole('row', { name: new RegExp(`${title}.*Pending`) })).toBeVisible()
  await section.getByRole('button', { name: 'Copy new link' }).click()
  const confirm = page.getByRole('dialog', { name: 'Copy a new link' })
  await expect(confirm).toContainText('The previous link stops working, also one that was sent by email.') // AC-47.23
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
    for (const replaced of [new URL(link).pathname, mailedLink]) {
      await stale.goto(replaced)
      await expect(stale.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
    }
  } finally {
    await stale.context().close()
  }
})
