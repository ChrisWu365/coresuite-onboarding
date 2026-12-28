import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { fillNewCandidate, publishContractTemplate } from './support/candidate'
import { signAgreement } from './support/onboard-worker'
import { signIn } from './support/sign-in'

// AC-49.8. The E2E stack sends no email, so the link is read from the page.
test('AC-49.8 HR closes a candidate who has signed as withdrawn and keeps the signed agreement', async ({ page, request, browser, baseURL }) => {
  test.slow() // the agreement is generated and signed first
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Withdrew ${suffix}`
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Pacific/Auckland' }).format(new Date())

  await signIn(page)
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const sheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(sheet, { name, email: `e2e-withdrew-${suffix}@example.com`, role: 'Cleaner' })
  await sheet.getByRole('button', { name: 'Create candidate' }).click()
  const created = page.getByRole('dialog', { name: 'Candidate created' })
  const link = new URL(await created.getByLabel('Submission link').inputValue()).pathname
  await created.getByRole('button', { name: 'Done' }).click()

  await signAgreement(request, link.split('/').pop()!)
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  await page.reload()
  await expect(page.locator('h1 + span')).toHaveText('Contract signed')

  await page.getByRole('button', { name: 'Close candidate' }).click()
  const dialog = page.getByRole('dialog', { name: 'Close candidate' })
  await dialog.getByRole('radio', { name: 'The candidate withdrew' }).check()
  await dialog.getByLabel('Date they told you').fill(today)
  await dialog.getByLabel('How they told you').selectOption({ label: 'Phone' })
  await dialog.getByRole('button', { name: 'Close candidate' }).click()
  await expect(dialog).toBeHidden()

  await expect(page.locator('h1 + span')).toHaveText('Closed')
  const outcome = /The candidate withdrew\. They told HR on .+ by phone\./
  await expect(page.getByRole('status').filter({ hasText: outcome })).toBeVisible()
  await expect(page.getByRole('list', { name: 'History' }).getByText(outcome)).toBeVisible()

  const [download] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('button', { name: 'Download signed agreement PDF' }).click(),
  ])
  expect((await readFile(await download.path())).subarray(0, 5).toString()).toBe('%PDF-')

  // The candidate is a different person with no session: a brand-new browser context.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  try {
    const visitor = await context.newPage()
    await visitor.goto(link)
    await expect(visitor.getByRole('heading', { name: 'This application is closed' })).toBeVisible()
    await expect(visitor.getByText('You can no longer use this link. Please contact HR if you have a question.')).toBeVisible()
  } finally {
    await context.close()
  }
})
