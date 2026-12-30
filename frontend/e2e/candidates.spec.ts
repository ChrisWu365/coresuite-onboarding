import { expect, test } from '@playwright/test'
import { completeAndSubmit, fillNewCandidate, publishContractTemplate } from './support/candidate'
import { showAllHistory } from './support/history'
import { signIn } from './support/sign-in'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

test('AC-64.10 the admin takes a candidate from the invite through review to a generated agreement', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own candidate.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Candidate ${suffix}`

  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)

  // Create: the invite locks the newest active template, so publish one first; the link is shown once, with its expiry.
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await expect(page.getByRole('heading', { name: 'Candidates' })).toBeVisible()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-undeliverable-${suffix}@example.com`, role: 'Site Supervisor', review: true })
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

  // AC-22.13: the list shows the next step for the Invited status.
  await expect(page.getByRole('row', { name: new RegExp(name) }).getByText('Waiting for details')).toBeVisible()

  // The candidate fills in the wizard through the public API.
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Regenerate link' })).toBeVisible()
  await completeAndSubmit(request, token)
  const candidateCard = page.getByRole('region', { name: 'Candidate', exact: true })
  await candidateCard.getByRole('button', { name: 'Show pay rate' }).click() // AC-41.3
  await expect(candidateCard.getByText('$28.50 per hour')).toBeVisible()

  // Review: the candidate waits for HR; ask for changes (reason required).
  await page.reload()
  await expect(page.locator('h1 + span')).toHaveText('Pending review')
  // AC-22.16 / AC-22.17: the header holds the actions of this status, and the progress bar waits on the Review step.
  const actions = page.getByRole('region', { name: 'Actions' })
  await expect(actions.getByRole('button', { name: 'Close candidate' })).toBeVisible()
  await expect(actions.getByRole('button', { name: 'Approve & Generate Contract' })).toBeVisible()
  await expect(page.getByRole('list', { name: 'Onboarding progress' }).locator('[aria-current="step"]')).toHaveText('Review')
  await page.getByRole('button', { name: 'Request changes' }).click()
  const reasonDialog = page.getByRole('dialog', { name: 'Request changes' })
  await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
  await expect(reasonDialog.getByText('Reason is required.')).toBeVisible()
  await reasonDialog.getByLabel('Reason').fill('Please double-check the address')
  await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
  // AC-46.22: a new link is issued; the mailbox refuses the address (AC-64.2), so the email fails and the link is shown to copy.
  const changes = page.getByRole('dialog', { name: 'Changes requested' })
  await expect(changes.getByRole('alert')).toContainText('The email could not be sent')
  const newToken = new URL(await changes.getByLabel('Submission link').inputValue()).pathname.split('/').pop()!
  expect(newToken).not.toBe(token)
  await changes.getByRole('button', { name: 'Done' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Reason: Please double-check the address' })).toBeVisible()
  await expect(page.locator('h1 + span')).toHaveText('Invited')

  // The candidate resubmits with the new link; the admin approves and generates the agreement (the pay rate stays).
  const resubmit = await request.post(`/api/public/candidates/${newToken}/submit`)
  expect(resubmit.ok(), `POST submit answered ${resubmit.status()}`).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Approve & Generate Contract' }).click()
  const approveDialog = page.getByRole('dialog', { name: 'Approve & Generate Contract' })
  await expect(approveDialog.getByLabel('Pay rate (NZD per hour)')).toHaveValue('28.5')
  await approveDialog.getByRole('button', { name: 'Approve & Generate Contract' }).click()
  // This email fails too: the new link is shown to copy.
  const generated = page.getByRole('dialog', { name: 'Agreement generated' })
  await expect(generated.getByLabel('Submission link')).toBeVisible({ timeout: 60_000 })
  await expect(generated.getByRole('alert')).toContainText('The email could not be sent')
  await generated.getByRole('button', { name: 'Done' }).click()
  await expect(page.locator('h1 + span')).toHaveText('Contract ready')
  await expect(page.getByRole('region', { name: 'Agreement' }).getByRole('button', { name: 'Download agreement PDF' })).toBeVisible()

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

  // AC-17.2 / AC-17.12: a candidate in Contract ready offers neither the removed Convert nor an activation (only a finished onboarding does).
  await expect(page.getByRole('button', { name: /Convert|Activate/ })).toBeHidden()

  // The history lists every step, oldest first (the panel shows the latest three until "Show all").
  await showAllHistory(page)
  const steps = page.getByRole('list', { name: 'History' }).getByRole('listitem')
  await expect(steps).toHaveCount(13)
  // The candidate's four wizard step saves each write a history row (step name only).
  const expectedSteps = [
    'Candidate created',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Document uploaded',
    'Submitted by the candidate',
    'Sent to HR for review',
    'Changes requested',
    'Submitted by the candidate',
    'Sent to HR for review',
    'Approved',
    'Document uploaded',
  ]
  for (const [index, title] of expectedSteps.entries()) {
    await expect(steps.nth(index)).toContainText(title)
  }
})
