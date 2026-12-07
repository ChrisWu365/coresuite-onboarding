import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './support/candidate'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// AC-13.22: invite with review off, the candidate completes step 1 and downloads the unsigned draft at step 2.
test('the candidate who needs no review gets the agreement right after step 1 and downloads the unsigned draft', async ({ page, browser, baseURL }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Agreement Worker ${suffix}`

  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'])
  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)

  // The invite locks the newest active template, so publish one of our own first.
  const templateTitle = await publishContractTemplate(page)
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-agreement-${suffix}@example.com`, role: 'Site Supervisor' })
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
  } finally {
    await context.close()
  }

  // The admin sees the contract-ready candidate, the locked template and the generated agreement.
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.locator('h1 + span')).toHaveText('Contract ready')
  const agreement = page.getByRole('region', { name: 'Agreement' })
  await expect(agreement.getByText(`${templateTitle}, version 1`)).toBeVisible()
  await expect(agreement.getByRole('button', { name: 'Download agreement PDF' })).toBeVisible()
})
