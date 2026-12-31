import { expect, test, type Browser, type Page } from '@playwright/test'
import { approveAndGenerate, publishContractTemplate } from './support/candidate'
import { showAllHistory } from './support/history'
import { linkIn, waitForEmail } from './support/mailbox'
import { signIn } from './support/sign-in'

// The smallest bodies the server accepts: it only checks the file signature (PNG here, as a phone photo would be).
const pngBytes = Buffer.concat([Buffer.from('89504e470d0a1a0a', 'hex'), Buffer.from('not a real image, the signature is enough')])

// The candidate is a different person with no session: always a brand-new browser context, on a 360 px phone screen.
async function newCandidatePage(browser: Browser, baseURL: string | undefined): Promise<Page> {
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, viewport: { width: 360, height: 740 } })
  return context.newPage()
}

// Labels are substrings by default: "Mobile phone" would also match "Emergency contact phone".
const field = (page: Page, label: string) => page.getByLabel(label, { exact: true })
const stepIs = (page: Page, text: string) => expect(page.getByText(/^Step \d of 5:/)).toHaveText(text)
const next = (page: Page) => page.getByRole('button', { name: 'Next' }).click()
const answer = (page: Page, question: string, choice: 'Yes' | 'No') => page.getByRole('group', { name: question }).getByLabel(choice).check()

async function fillIdentity(page: Page, address: string) {
  await field(page, 'Legal first name').fill('Augusta')
  await field(page, 'Legal last name').fill('Lovelace')
  await field(page, 'Date of birth').fill('1990-04-02')
  await field(page, 'Residential address').fill(address)
  await field(page, 'Mobile phone').fill('021 555 0100')
  await field(page, 'Emergency contact name').fill('Charles Babbage')
  await field(page, 'Emergency contact relationship').fill('Friend')
  await field(page, 'Emergency contact phone').fill('021 555 0199')
}

async function expectNoHorizontalScroll(page: Page) {
  // A string expression: the e2e project has no DOM types, and the page's own layout is what is measured.
  const overflow = await page.evaluate<number>('document.documentElement.scrollWidth - document.documentElement.clientWidth')
  expect(overflow).toBeLessThanOrEqual(0)
}

test('an unknown link shows that it is not valid, without any sign-in', async ({ browser, baseURL }) => {
  const page = await newCandidatePage(browser, baseURL)
  try {
    await page.goto('/onboard/this-token-does-not-exist')

    await expect(page.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
    await expect(page).toHaveURL(/\/onboard\/this-token-does-not-exist$/)
    await expect(page.getByRole('navigation')).toBeHidden()
    // AC-25.1 / AC-25.11: the portal frame (product header, secure link) around one state card.
    await expect(page.getByRole('banner').getByText('CoreSuite')).toBeVisible()
    await expect(page.getByRole('banner').getByText('Secure link')).toBeVisible()
  } finally {
    await page.context().close()
  }
})

test('AC-64.11 the candidate completes the wizard on a phone, the admin reviews and generates the agreement', async ({ page, browser, baseURL }) => {
  test.slow() // much happens before the wait for the email
  // The database is shared and never reset: every run needs its own candidate.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const email = `e2e-portal-${suffix}@example.com`
  const name = `E2E Portal ${suffix}`

  // Admin: sign in and create the candidate with pay rate and mobile; the link is shown once.
  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Preferred name').fill(name)
  await createSheet.getByLabel('Email', { exact: true }).fill(email)
  await createSheet.getByLabel('Mobile phone (optional)').fill('021 555 0123')
  await createSheet.getByLabel('Job role').fill('Site Supervisor')
  await createSheet.getByLabel('Pay rate (NZD per hour)').fill('31.25')
  await createSheet.getByLabel('Start date').fill(new Date(Date.now() + 14 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10))
  await expect(createSheet.getByLabel('Contract template')).toBeVisible()
  await createSheet.getByLabel('Review the details before the agreement is generated').check()
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  // The sheet title changes on success, so the dialog's accessible name changes with it.
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = await createdSheet.getByLabel('Submission link').inputValue()
  expect(new URL(link).pathname).toMatch(/^\/onboard\/.{20,}$/)
  await createdSheet.getByRole('button', { name: 'Done' }).click()

  // Candidate (fresh, signed-out context, 360 px wide): walks through the five steps.
  const candidate = await newCandidatePage(browser, baseURL)
  try {
    await candidate.goto(new URL(link).pathname)
    await expect(candidate.getByRole('heading', { name: 'Complete your details' })).toBeVisible()
    await expect(candidate.getByText(name, { exact: true })).toBeVisible()
    await expect(candidate.getByText('Site Supervisor', { exact: true })).toBeVisible()
    await expect(candidate.getByText(/This link expires /)).toBeVisible()
    await stepIs(candidate, 'Step 1 of 5: Your details')
    await expect(field(candidate, 'Mobile phone')).toHaveValue('021 555 0123')
    // AC-25.15: no horizontal scroll at 360 px.
    await expectNoHorizontalScroll(candidate)

    // Step 1: an empty step is not saved; then the identity.
    await next(candidate)
    await expect(candidate.getByText('Legal first name is required.')).toBeVisible()
    await fillIdentity(candidate, '1 Queen Street, Auckland')
    await next(candidate)
    await stepIs(candidate, 'Step 2 of 5: Right to work')

    // Reloading resumes at the first incomplete step.
    await candidate.reload()
    await stepIs(candidate, 'Step 2 of 5: Right to work')

    // Step 2: a work visa needs an expiry date and a proof file.
    await field(candidate, 'Right to work status').selectOption('WorkVisa')
    await next(candidate)
    await expect(candidate.getByText('Visa expiry date is required.')).toBeVisible()
    await field(candidate, 'Visa expiry date').fill(`${new Date().getFullYear() + 5}-01-01`)
    await next(candidate)
    await expect(candidate.getByText('Upload a proof of your right to work.')).toBeVisible()
    await field(candidate, 'Proof of right to work').setInputFiles({ name: 'visa.png', mimeType: 'image/png', buffer: pngBytes })
    await next(candidate)
    await stepIs(candidate, 'Step 3 of 5: Tax and bank')

    // Step 3: a wrong IRD number is refused, then the valid one.
    await field(candidate, 'IRD number').fill('49091851')
    await field(candidate, 'Tax code').selectOption('M SL')
    await field(candidate, 'KiwiSaver').selectOption('Enrolled')
    await field(candidate, 'KiwiSaver contribution rate').selectOption('3.5')
    await field(candidate, 'Bank account number').fill('12-3456-7890123-00')
    await next(candidate)
    await expect(candidate.getByText('This is not a valid IRD number.')).toBeVisible()
    await field(candidate, 'IRD number').fill('49091850')
    await next(candidate)
    await stepIs(candidate, 'Step 4 of 5: Health')

    // Step 4: every question needs an answer; details where a follow-up is needed.
    await next(candidate)
    await expect(candidate.getByText('Answer yes or no.')).toHaveCount(5)
    await answer(candidate, 'Do you have a communicable illness or infectious disease?', 'No')
    await answer(candidate, 'Do you have a skin condition that could affect food handling?', 'No')
    await answer(candidate, 'Do you have any allergies?', 'Yes')
    await next(candidate)
    await expect(candidate.getByText('Give details for this answer.')).toBeVisible()
    await candidate.getByRole('group', { name: 'Do you have any allergies?' }).getByRole('textbox').fill('Peanuts')
    await answer(candidate, 'Are you fit to work in chiller or cold-storage areas?', 'Yes')
    await answer(candidate, 'Are you able to do manual lifting?', 'Yes')
    await next(candidate)

    // Step 5: review, then submit.
    await stepIs(candidate, 'Step 5 of 5: Review and submit')
    await expect(candidate.getByText('049091850')).toBeVisible()
    // AC-25.7: the documents are a list (not a table); "Add a document" reveals the upload form.
    await expect(candidate.getByRole('region', { name: 'Documents' }).getByText('visa.png')).toBeVisible()
    await expect(candidate.getByLabel('Document type')).toHaveCount(0)
    await candidate.getByRole('button', { name: 'Add a document' }).click()
    await expect(candidate.getByLabel('Document type')).toBeVisible()
    // AC-25.15: no horizontal scroll at 360 px.
    await expectNoHorizontalScroll(candidate)
    await candidate.getByRole('button', { name: 'Submit my details' }).click()
    await expect(candidate.getByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeVisible()

    // Reopening the link: the details are locked and shown read-only (AC-11.11, see portal-summary.spec.ts).
    await candidate.reload()
    await expect(candidate.getByRole('heading', { name: 'Your submitted details' })).toBeVisible()

    // Admin: the detail page shows everything, the follow-up flagged, the proof listed; ask for changes.
    await page.getByRole('link', { name }).click()
    await expect(page.getByRole('heading', { name })).toBeVisible()
    const candidateCard = page.getByRole('region', { name: 'Candidate', exact: true })
    await expect(candidateCard.getByText('$••.•• per hour')).toBeVisible() // AC-41.3: hidden until Show
    await candidateCard.getByRole('button', { name: 'Show pay rate' }).click()
    await expect(candidateCard.getByText('$31.25 per hour')).toBeVisible()
    const tax = page.getByRole('region', { name: 'Tax and bank' })
    await tax.getByRole('button', { name: 'Show tax and bank details' }).click() // AC-28.5
    await expect(tax.getByText('049091850', { exact: true })).toBeVisible()
    await expect(tax.getByText('12-3456-7890123-000', { exact: true })).toBeVisible()
    await expect(tax.getByText('3.5 %')).toBeVisible()
    await expect(page.getByRole('region', { name: 'Right to work' }).getByText('Work visa')).toBeVisible()
    const health = page.getByRole('region', { name: 'Health declarations' })
    await health.getByRole('button', { name: 'Show health declarations' }).click() // AC-28.5
    await expect(health.getByText('Needs follow-up')).toHaveCount(1)
    await expect(health.getByText('Peanuts')).toBeVisible()
    const proofRow = page.getByRole('row', { name: /visa\.png/ })
    await expect(proofRow.getByText('Right to work proof')).toBeVisible()
    await page.getByRole('button', { name: 'Request changes' }).click()
    const reasonDialog = page.getByRole('dialog', { name: 'Request changes' })
    await reasonDialog.getByLabel('Reason').fill('Please double-check the address')
    await reasonDialog.getByRole('button', { name: 'Request changes' }).click()
    // AC-46.22 / AC-46.24 / AC-64.11: a new link is issued and emailed; the candidate opens the one from the email.
    const changes = page.getByRole('dialog', { name: 'Changes requested' })
    await expect(changes.getByRole('status')).toContainText(`The link was sent to ${email}.`)
    const mailed = await waitForEmail(email, 'Please update your details')
    expect(mailed.text).toContain('Please double-check the address')
    const newLink = linkIn(mailed)
    expect(newLink).toBe(new URL(await changes.getByLabel('Submission link').inputValue()).pathname)
    await changes.getByRole('button', { name: 'Done' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Reason: Please double-check the address' })).toBeVisible()

    // Candidate: the new link opens on the review with the note, and the address can be changed.
    await candidate.goto(newLink)
    await expect(candidate.getByRole('note')).toContainText('Please double-check the address')
    await stepIs(candidate, 'Step 5 of 5: Review and submit')
    for (let back = 0; back < 4; back++) await candidate.getByRole('button', { name: 'Back' }).click()
    await stepIs(candidate, 'Step 1 of 5: Your details')
    await expect(field(candidate, 'Residential address')).toHaveValue('1 Queen Street, Auckland')
    await expect(field(candidate, 'Legal first name')).toHaveValue('Augusta')
    await field(candidate, 'Residential address').fill('2 Queen Street, Auckland')
    for (const step of ['Step 2 of 5: Right to work', 'Step 3 of 5: Tax and bank', 'Step 4 of 5: Health', 'Step 5 of 5: Review and submit']) {
      await next(candidate)
      await stepIs(candidate, step)
    }
    await candidate.getByRole('button', { name: 'Submit my details' }).click()
    await expect(candidate.getByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeVisible()
  } finally {
    await candidate.context().close()
  }

  // Admin: review again, approve and generate the agreement.
  await page.reload()
  await page.getByRole('region', { name: 'Identity' }).getByRole('button', { name: 'Show identity details' }).click() // AC-28.5
  await expect(page.getByText('2 Queen Street, Auckland')).toBeVisible()
  await approveAndGenerate(page)
  await expect(page.locator('h1 + span')).toHaveText('Contract ready')

  // The history lists every step, oldest first (the panel shows the latest three until "Show all").
  await showAllHistory(page)
  const steps = page.getByRole('list', { name: 'History' }).getByRole('listitem')
  await expect(steps).toHaveCount(16)
  // Every step save writes a history row (step name only); the re-edit after "changes requested" saves all four again.
  const expectedSteps = [
    'Candidate created',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Document uploaded',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Submitted by the candidate',
    'Sent to HR for review',
    'Changes requested',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Onboarding step saved by the candidate',
    'Submitted by the candidate',
    'Sent to HR for review',
    'Approved',
  ]
  for (const [index, title] of expectedSteps.entries()) {
    await expect(steps.nth(index)).toContainText(title)
  }
})
