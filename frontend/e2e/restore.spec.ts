import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { expect, test, type Page } from '@playwright/test'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './support/candidate'

// AC-36.9 and AC-36.16, in two runs around CI's backup, deletion and restore of the whole stack (ci.yml, job e2e). Only
// RESTORE_STATE, a file that carries the candidate from the first run to the second, turns these specs on
// (playwright.config.ts): the normal suite has no restore between them.
const state = process.env.RESTORE_STATE!
const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

async function signIn(page: Page) {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
  await page.goto('/')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)
}

const openCandidates = (page: Page) => page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()

test('before the backup: a candidate with personal details, a file and an open link', async ({ page, request }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Restore ${suffix}`
  await signIn(page)
  await publishContractTemplate(page)
  await openCandidates(page)
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name, email: `e2e-restore-${suffix}@example.com`, role: 'Cleaner', review: true })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const link = await page.getByRole('dialog', { name: 'Candidate created' }).getByLabel('Submission link').inputValue()
  const path = new URL(link).pathname
  await completeSteps(request, path.split('/').pop()!)
  writeFileSync(state, JSON.stringify({ name, path }))
})

test('after the restore: the sign-in, the link, the personal details and the file still work', async ({ page, browser, baseURL }) => {
  expect(existsSync(state), 'the first run saved its candidate').toBe(true)
  const { name, path } = JSON.parse(readFileSync(state, 'utf8')) as { name: string; path: string }

  // The candidate has no session: the open link alone shows the decrypted details, and can still be submitted.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  const candidate = await context.newPage()
  await candidate.goto(path)
  await expect(candidate.getByText('049091850')).toBeVisible()
  await candidate.getByRole('button', { name: 'Submit my details' }).click()
  await expect(candidate.getByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeVisible()
  await context.close()

  await signIn(page)
  await openCandidates(page)
  await page.getByRole('link', { name }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  const [download] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('button', { name: 'Download passport.pdf' }).click(),
  ])
  // Files are encrypted at rest: readable content proves that the file and its key came back together.
  expect(readFileSync(await download.path(), 'utf8')).toContain('%PDF-1.4')
})
