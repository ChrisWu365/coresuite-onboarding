import { expect, test } from '@playwright/test'
import { completeAndSubmit, fillNewCandidate, publishContractTemplate } from './support/candidate'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// AC-28.9 (with AC-28.2, AC-28.3, AC-28.5).
test('AC-28.9 the admin sees IRD and bank account masked and health as a status line, and Show reveals the tax and bank details', async ({ page }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Masking ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-masking-${suffix}@example.com`, role: 'Cleaner', review: true })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const link = await page.getByRole('dialog', { name: 'Candidate created' }).getByLabel('Submission link').inputValue()
  const token = new URL(link).pathname.split('/').pop()!

  // The candidate fills and submits through the public API (apply.spec.ts covers the wizard UI).
  await completeAndSubmit(page.request, token)

  await page.reload()
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()

  const tax = page.getByRole('region', { name: 'Tax and bank' })
  await expect(tax.getByText('••••••850', { exact: true })).toBeVisible()
  await expect(tax.getByText('••-••••-••••••3-000', { exact: true })).toBeVisible()
  await expect(page.getByText('049091850', { exact: true })).toHaveCount(0)
  await expect(page.getByText('12-3456-7890123-000', { exact: true })).toHaveCount(0)
  await expect(page.getByRole('region', { name: 'Health declarations' }).getByText('Completed', { exact: true })).toBeVisible()

  await tax.getByRole('button', { name: 'Show tax and bank details' }).click()
  await expect(tax.getByText('049091850', { exact: true })).toBeVisible()
  await expect(tax.getByText('12-3456-7890123-000', { exact: true })).toBeVisible()
  await expect(tax.getByRole('button', { name: 'Hide tax and bank details' })).toBeVisible()
})
