import path from 'node:path'
import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './support/candidate'
import { answerFirstOptions, completeOtherDocuments, drawSignature, scrollToEnd } from './support/induction'
import { fillQuiz } from './support/hs-quiz'
import { showAllHistory } from './support/history'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// `npm run e2e` runs from the frontend folder.
const fixture = (name: string) => path.join(process.cwd(), 'e2e', 'fixtures', name)

const declaration =
  "I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules."

// AC-16.17. Needs the Gotenberg converter of the E2E stack (the Word file becomes the stored PDF, and so the agreement too).
test('AC-16.17 the candidate reads the H&S document, fails the quiz once, passes it, signs the declaration and the admin sees ReadyForActivation', async ({ page, browser, baseURL }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Induction Worker ${suffix}`
  const title = `E2E Induction ${suffix}`

  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'])
  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)

  // The invite locks the mandatory H&S documents: publish one with a quiz first (a mandatory document needs one, AC-15.7).
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const upload = page.getByRole('dialog', { name: 'Upload H&S document' })
  await upload.getByLabel('Title').fill(title)
  await upload.getByLabel('File (PDF or Word)').setInputFiles(fixture('contract-template.docx'))
  await fillQuiz(upload)
  await upload.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(upload).toBeHidden()

  // Invite with review off: the agreement is ready right after step 1.
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-induction-${suffix}@example.com`, role: 'Site Supervisor' })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const submissionLink = createdSheet.getByLabel('Submission link')
  await expect(submissionLink).toBeVisible()
  const linkPath = new URL(await submissionLink.inputValue()).pathname
  const token = linkPath.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()

  // The candidate: a phone, no session.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, viewport: { width: 360, height: 740 } })
  const candidate = await context.newPage()
  try {
    await completeSteps(candidate.request, token)
    await candidate.goto(linkPath)
    await candidate.getByRole('button', { name: 'Submit my details' }).click()

    // Step 2: sign the agreement.
    await expect(candidate.getByRole('heading', { name: 'Your employment agreement' })).toBeVisible({ timeout: 60_000 })
    // The rendered agreement replaces a one-line loading text above the pad and pushes the pad down: drawing before
    // that lands the strokes off the pad, and "Sign Agreement" stays disabled (CI run 48829171572).
    await expect(candidate.getByRole('group', { name: 'Agreement pages' })).toBeVisible({ timeout: 30_000 })
    await candidate.getByLabel(/I consent to receiving and signing this Individual Employment Agreement/).check()
    await drawSignature(candidate)
    await candidate.getByRole('button', { name: 'Sign Agreement' }).click()

    // Step 3 (AC-16.1): the document is rendered in the page; the quiz stays locked until its end was scrolled to.
    await expect(candidate.getByRole('heading', { name: 'Health & Safety induction' })).toBeVisible({ timeout: 60_000 })
    const document = candidate.getByRole('region', { name: title })
    await expect(document.getByLabel(`${title} page 1`, { exact: false })).toBeVisible({ timeout: 30_000 })
    await expect(document.getByRole('button', { name: 'Submit answers' })).toBeDisabled()
    await scrollToEnd(document)

    // AC-16.3: a wrong answer shows the score and the wrong question numbers, and the candidate retries at once.
    for (const n of [1, 2, 3]) await document.getByLabel(`Right ${n}`).check()
    await document.getByRole('button', { name: 'Submit answers' }).click()
    await expect(document.getByRole('alert')).toHaveText('0 of 3 correct. Check questions 1, 2 and 3 and try again.')
    await answerFirstOptions(document)
    await expect(document.getByText('Completed', { exact: true })).toBeVisible()

    // Leftover mandatory documents of other specs are locked to this candidate as well.
    await completeOtherDocuments(candidate, title)

    // AC-16.6: the declaration, a signature, "Sign declaration".
    const signButton = candidate.getByRole('button', { name: 'Sign declaration' })
    await candidate.getByLabel(declaration).check()
    await expect(signButton).toBeDisabled()
    await drawSignature(candidate)
    await expect(signButton).toBeEnabled()
    await signButton.click()
    await expect(candidate.getByRole('heading', { name: 'Your onboarding is complete' })).toBeVisible({ timeout: 60_000 })

    // AC-16.13: reopening the link shows the completed summary with the acknowledgement download.
    await candidate.reload()
    await expect(candidate.getByRole('heading', { name: 'Your onboarding is complete' })).toBeVisible()
    const [download] = await Promise.all([
      candidate.waitForEvent('download'),
      candidate.getByRole('button', { name: 'Download signed H&S acknowledgement' }).click(),
    ])
    expect((await readFile(await download.path())).subarray(0, 5).toString()).toBe('%PDF-')
  } finally {
    await context.close()
  }

  // AC-16.14: the admin sees ReadyForActivation, the outcome per version and the induction details.
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await expect(page.locator('h1 + span')).toHaveText('Ready for activation')
  await expect(page.getByRole('region', { name: 'Agreement' }).getByText(/Quiz passed .*, 2 attempts/)).toBeVisible()
  const induction = page.getByRole('region', { name: 'H&S induction' })
  await expect(induction.getByText('Drawn', { exact: true })).toBeVisible()
  await expect(induction.getByText(/NZDT|NZST/)).toBeVisible()
  await expect(induction.getByText(/^[0-9a-f]{64}$/)).toHaveCount(1)
  const [adminDownload] = await Promise.all([
    page.waitForEvent('download'),
    induction.getByRole('button', { name: 'Download H&S acknowledgement PDF' }).click(),
  ])
  expect((await readFile(await adminDownload.path())).subarray(0, 5).toString()).toBe('%PDF-')
  await showAllHistory(page)
  await expect(page.getByRole('list', { name: 'History' }).getByText('H&S induction signed by the candidate')).toBeVisible()
})
