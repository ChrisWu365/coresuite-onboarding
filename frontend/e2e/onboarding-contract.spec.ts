import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './support/candidate'
import { waitForEmail } from './support/mailbox'
import { signIn } from './support/sign-in'

// AC-13.22 / AC-14.13: invite with review off, the candidate completes step 1, downloads the unsigned draft, signs at step 2
// and downloads the signed copy; the admin sees ContractSigned and the signature details.
test('the candidate who needs no review gets the agreement right after step 1, signs it and the admin sees the signature', async ({ page, browser, baseURL }) => {
  test.slow() // much happens before the wait for the email
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Agreement Worker ${suffix}`
  const email = `e2e-agreement-${suffix}@example.com`

  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'])
  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)

  // The invite locks the newest active template, so publish one of our own first.
  const templateTitle = await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email, role: 'Site Supervisor' })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()

  // The link is copied from the UI, as the recruiter would send it.
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  await expect(createdSheet.getByLabel('Submission link')).toBeVisible()
  await createdSheet.getByRole('button', { name: 'Copy link' }).click()
  await expect(createdSheet.getByRole('button', { name: 'Copied' })).toBeVisible()
  const link = await page.evaluate<string>('navigator.clipboard.readText()')
  expect(link).toBe(await createdSheet.getByLabel('Submission link').inputValue())
  const path = new URL(link).pathname
  const token = path.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()

  // The candidate: a phone, no session. Step 1 (the details) is saved, then the review and the submit run in the UI.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, viewport: { width: 360, height: 740 } })
  const candidate = await context.newPage()
  try {
    await completeSteps(candidate.request, token)
    await candidate.goto(path)
    await expect(candidate.getByText('Review your details')).toBeVisible()
    await candidate.getByRole('button', { name: 'Submit my details' }).click()

    // Step 2: the agreement from the locked template, view only.
    await expect(candidate.getByRole('heading', { name: 'Your employment agreement' })).toBeVisible({ timeout: 60_000 })
    await expect(candidate.getByText(templateTitle)).toBeVisible()
    await expect(candidate.getByText('Site Supervisor')).toBeVisible()
    await expect(candidate.getByText('$28.50 per hour')).toBeVisible()
    const [download] = await Promise.all([
      candidate.waitForEvent('download'),
      candidate.getByRole('button', { name: 'Download unsigned draft' }).click(),
    ])
    expect(download.suggestedFilename()).toBe('Employment agreement (unsigned draft).pdf')
    const pdf = await readFile(await download.path())
    expect(pdf.subarray(0, 5).toString()).toBe('%PDF-')

    // Reopening the link lands on the same step.
    await candidate.reload()
    await expect(candidate.getByRole('heading', { name: 'Your employment agreement' })).toBeVisible()

    // AC-14.1: the PDF renders in the page; signing is disabled until consent and a signature are given.
    await expect(candidate.getByLabel('Agreement page 1', { exact: false })).toBeVisible({ timeout: 30_000 })
    const consent = candidate.getByLabel(/I consent to receiving and signing this Individual Employment Agreement/)
    const signButton = candidate.getByRole('button', { name: 'Sign Agreement' })
    await expect(consent).not.toBeChecked()
    await expect(signButton).toBeDisabled()

    // AC-14.2 / AC-14.13: consent, a signature drawn with mouse moves, sign.
    await consent.check()
    await expect(signButton).toBeDisabled()
    const pad = candidate.getByLabel('Signature drawing area')
    await pad.scrollIntoViewIfNeeded()
    const box = (await pad.boundingBox())!
    await candidate.mouse.move(box.x + 20, box.y + box.height / 2)
    await candidate.mouse.down()
    await candidate.mouse.move(box.x + box.width / 3, box.y + 20, { steps: 8 })
    await candidate.mouse.move(box.x + (2 * box.width) / 3, box.y + box.height - 20, { steps: 8 })
    await candidate.mouse.move(box.x + box.width - 20, box.y + box.height / 2, { steps: 8 })
    await candidate.mouse.up()
    await expect(signButton).toBeEnabled()
    await signButton.click()

    // AC-14.9 / AC-16.1: step 3 opens with the signed agreement and the sealed PDF and the copy that was emailed.
    await expect(candidate.getByRole('heading', { name: 'Your agreement is signed' })).toBeVisible({ timeout: 60_000 })
    await expect(candidate.getByText('We could not email you a copy of the signed agreement', { exact: false })).toHaveCount(0)
    const copy = await waitForEmail(email, 'Your signed employment agreement')
    expect(copy.attachments).toHaveLength(1)
    const [signedDownload] = await Promise.all([
      candidate.waitForEvent('download'),
      candidate.getByRole('button', { name: 'Download signed agreement' }).click(),
    ])
    const signedPdf = await readFile(await signedDownload.path())
    expect(signedPdf.subarray(0, 5).toString()).toBe('%PDF-')
    expect(copy.attachments[0].size).toBe(signedPdf.length)

    // Reopening the link lands on step 3, which keeps the signed agreement and its download.
    await candidate.reload()
    await expect(candidate.getByRole('heading', { name: 'Your agreement is signed' })).toBeVisible()
  } finally {
    await context.close()
  }

  // The admin sees the contract-ready candidate, the locked template and the generated agreement.
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.locator('h1 + span')).toHaveText('Contract signed')
  const agreement = page.getByRole('region', { name: 'Agreement' })
  await expect(agreement.getByText(`${templateTitle}, version 1`)).toBeVisible()
  await expect(agreement.getByRole('button', { name: 'Download agreement PDF' })).toBeVisible()

  // AC-14.10: the signature details and the sealed PDF.
  const signature = page.getByRole('region', { name: 'Signature' })
  await expect(signature.getByText('Drawn', { exact: true })).toBeVisible()
  await expect(signature.getByText(/NZDT|NZST/)).toBeVisible()
  await expect(signature.getByText(/^[0-9a-f]{64}$/)).toHaveCount(2)
  const [adminDownload] = await Promise.all([
    page.waitForEvent('download'),
    signature.getByRole('button', { name: 'Download signed agreement PDF' }).click(),
  ])
  expect((await readFile(await adminDownload.path())).subarray(0, 5).toString()).toBe('%PDF-')
})
