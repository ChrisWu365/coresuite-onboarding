import { expect, test } from '@playwright/test'
import { completeAndSubmit, fillNewCandidate, publishContractTemplate } from './support/candidate'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// AC-11.11 / AC-11.12 / AC-11.14. The expired-link path is not covered here: the stack cannot expire a link.
test('a finished candidate reopening the link sees a read-only summary with masked IRD and bank numbers', async ({ page, browser, baseURL }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Summary ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)
  await publishContractTemplate(page)
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-summary-${suffix}@example.com`, role: 'Site Supervisor', review: true })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = await createdSheet.getByLabel('Submission link').inputValue()
  const token = new URL(link).pathname.split('/').pop()!

  // The candidate fills and submits through the public API (apply.spec.ts covers the wizard UI).
  await completeAndSubmit(page.request, token)

  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, viewport: { width: 360, height: 740 } })
  const candidate = await context.newPage()
  try {
    await candidate.goto(new URL(link).pathname)

    await expect(candidate.getByRole('heading', { name: 'Your submitted details' })).toBeVisible()
    await expect(candidate.getByRole('status')).toHaveText('Submitted — HR is reviewing your details')
    await expect(candidate.getByText(name, { exact: true })).toBeVisible()
    const tax = candidate.getByRole('region', { name: 'Tax and bank' })
    await expect(tax.getByText('•••••850')).toBeVisible()
    await expect(tax.getByText(/^••••\d{4}$/)).toBeVisible()
    await expect(candidate.getByText('49091850')).toHaveCount(0)
    await expect(candidate.getByText('12-3456-7890123')).toHaveCount(0)
    await expect(candidate.getByRole('region', { name: 'Documents' }).getByText('passport.pdf')).toBeVisible()
    await expect(candidate.getByRole('button')).toHaveCount(0)
    await expect(candidate.getByRole('link')).toHaveCount(0)
    await expect(candidate.locator('input, select, textarea')).toHaveCount(0)
  } finally {
    await context.close()
  }
})
