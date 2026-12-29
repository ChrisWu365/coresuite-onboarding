import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { expect, test, type Page } from '@playwright/test'
import { askForDeletion, createCompany, openCompanies } from './support/companies'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './support/candidate'
import { openPlatformAdmin } from './support/menus'
import { signIn } from './support/sign-in'

// AC-36.9 and AC-36.16, in two runs around CI's backup, deletion and restore of the whole stack (ci.yml, job e2e). Only
// RESTORE_STATE, a file that carries the candidate from the first run to the second, turns these specs on
// (playwright.config.ts): the normal suite has no restore between them.
const state = process.env.RESTORE_STATE!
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

// AC-60.21 and AC-60.22. Nobody can wait 90 days here, so the backup holds a company that exists, and CI puts a line about its
// deletion on the list next to the backup, as if it had been deleted after the backup was made.
const companiesState = `${state}.companies`

test('before the backup: a company that is deleted later and one that is leaving', async ({ page }) => {
  test.slow()
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const deleted = `E2E Deleted ${suffix}`
  const leaving = `E2E Hold ${suffix}`
  await signIn(page)
  await openPlatformAdmin(page)
  const tenantId = await createCompany(page, deleted)
  await openCompanies(page)
  await createCompany(page, leaving)
  await askForDeletion(page, leaving)
  const day = 24 * 60 * 60 * 1000
  const line = {
    id: crypto.randomUUID(),
    tenantId,
    reason: 'CompanyAsked',
    requestedAt: new Date(Date.now() - 91 * day).toISOString(),
    requestedBy: crypto.randomUUID(),
    deletedAt: new Date().toISOString(),
    rowCounts: { 'identity.tenants': 1 },
    fileCount: 0,
  }
  writeFileSync(companiesState, JSON.stringify({ tenantId, deleted, leaving }))
  writeFileSync(`${state}.jsonl`, `${JSON.stringify(line)}\n`)
})

test('after the restore: the deleted company is deleted again, and the leaving one is on hold', async ({ page }) => {
  test.slow()
  const { tenantId, deleted, leaving } = JSON.parse(readFileSync(companiesState, 'utf8')) as Record<string, string>
  await signIn(page)
  await openPlatformAdmin(page)
  // The first round runs right after the start.
  await expect(async () => {
    await page.reload()
    await expect(page.getByRole('cell', { name: tenantId })).toBeVisible({ timeout: 5_000 })
  }).toPass({ timeout: 60_000 })
  await expect(page.getByRole('link', { name: deleted, exact: true })).toHaveCount(0)
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name: leaving, exact: true }) })
  await expect(row.getByText('Deletion on hold')).toBeVisible()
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
