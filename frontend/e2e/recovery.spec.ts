import { expect, test, type Page } from '@playwright/test'
import { fillNewCandidate, publishContractTemplate } from './support/candidate'
import { signIn } from './support/sign-in'

const unique = () => `${Date.now()}-${Math.floor(Math.random() * 10_000)}`

async function openPlatform(page: Page) {
  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Platform' }).click()
  await expect(page.getByRole('heading', { name: 'Companies', level: 1 })).toBeVisible()
}

/** The company the administrator belongs to: the platform shell's way back is named after it. */
async function ownCompanyName(page: Page) {
  const text = await page.getByRole('button', { name: /^Back to / }).innerText()
  return text.replace(/^Back to /, '').trim()
}

// AC-34.20. The platform administrator sets, changes and clears the reply-to address of a company; the company itself cannot.
test('the administrator sets and clears a company reply-to address', async ({ page }) => {
  const name = `E2E Reply ${unique()}`
  await openPlatform(page)
  await page.getByRole('button', { name: 'New company' }).click()
  const sheet = page.getByRole('dialog', { name: 'New company' })
  await sheet.getByLabel('Name').fill(name)
  await sheet.getByRole('button', { name: 'Create company' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()

  const settings = page.getByRole('heading', { name: 'Email settings' }).locator('xpath=ancestor::section[1]')
  await expect(settings.getByText('None: replies are not delivered anywhere')).toBeVisible()

  await settings.getByRole('button', { name: 'Change' }).click()
  const dialog = page.getByRole('dialog', { name: 'Change reply-to address' })
  await dialog.getByLabel('Reply-to address (optional)').fill('not-an-email')
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(dialog.getByText('Enter a valid email address.')).toBeVisible()
  await dialog.getByLabel('Reply-to address (optional)').fill('office@e2e-crew.example.com')
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Reply-to address saved')).toBeVisible()
  await expect(settings.getByText('office@e2e-crew.example.com')).toBeVisible()

  await settings.getByRole('button', { name: 'Change' }).click()
  await page.getByRole('dialog', { name: 'Change reply-to address' }).getByRole('button', { name: 'Clear address' }).click()
  await expect(page.getByText('Reply-to address cleared')).toBeVisible()
  await expect(settings.getByText('None: replies are not delivered anywhere')).toBeVisible()
})

// AC-34.17, AC-34.24. A company that has owners takes a replacement owner only with a reason. The E2E stack sends no email, so the
// server answers 502 and saves nothing (AC-34.8): the card says so and no invitation is listed. The administrator's own row has no reset.
test('the administrator invites a replacement owner with a reason, and cannot reset their own two-factor', async ({ page }) => {
  await openPlatform(page)
  const company = await ownCompanyName(page)
  await page.getByRole('link', { name: company, exact: true }).click()
  await expect(page.getByRole('heading', { name: company, level: 1 })).toBeVisible()

  const members = page.getByRole('heading', { name: 'Members', level: 2 }).locator('xpath=ancestor::section[1]')
  const own = members.getByRole('row').filter({ has: page.getByText('You', { exact: true }) })
  await expect(own).toBeVisible()
  await expect(own.getByRole('button')).toHaveCount(0)

  await page.getByRole('button', { name: 'Invite a replacement owner' }).click()
  const dialog = page.getByRole('dialog', { name: 'Invite a replacement owner' })
  await dialog.getByLabel('Email').fill(`e2e-replacement-${unique()}@example.com`)
  await dialog.getByRole('button', { name: 'Send invitation' }).click()
  await expect(dialog.getByText('Give a reason.')).toBeVisible()
  await dialog.getByLabel('Reason').fill('E2E check')
  await dialog.getByRole('button', { name: 'Send invitation' }).click()

  await expect(dialog).toBeHidden()
  await expect(page.getByText('The invitation email could not be sent')).toBeVisible()
  await expect(page.getByText('Nothing was saved; try again.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Resend' })).toHaveCount(0)
})

// AC-34.21. The candidate portal names the company at the top; a link that is not valid names none.
test('the candidate portal shows the company name in its header', async ({ page, browser, baseURL }) => {
  const suffix = unique()
  await openPlatform(page)
  const company = await ownCompanyName(page)
  await page.getByRole('button', { name: `Back to ${company}` }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const sheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(sheet, { name: `E2E Company ${suffix}`, email: `e2e-company-${suffix}@example.com`, role: 'Site Supervisor' })
  await sheet.getByRole('button', { name: 'Create candidate' }).click()
  const created = page.getByRole('dialog', { name: 'Candidate created' })
  const link = await created.getByLabel('Submission link').inputValue()

  // The candidate is a different person with no session: a brand-new browser context.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, viewport: { width: 390, height: 740 } })
  try {
    const candidate = await context.newPage()
    await candidate.goto(new URL(link).pathname)
    await expect(candidate.getByRole('heading', { name: 'Complete your details' })).toBeVisible()
    await expect(candidate.getByRole('banner').getByText(company, { exact: true })).toBeVisible()

    await candidate.goto('/apply/this-token-does-not-exist')
    await expect(candidate.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
    await expect(candidate.getByRole('banner').getByText(company, { exact: true })).toHaveCount(0)
  } finally {
    await context.close()
  }
})
