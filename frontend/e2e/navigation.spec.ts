import { expect, test } from '@playwright/test'
import { completeAndSubmit, fillNewCandidate, publishContractTemplate } from './support/candidate'
import { signIn } from './support/sign-in'

test('AC-47.25 HR opens a task with several people, finds exactly them, removes the filter, opens one by the row and comes back', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own candidates.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const names = [`E2E Nav One ${suffix}`, `E2E Nav Two ${suffix}`]
  const nav = page.getByRole('navigation', { name: 'Main' })

  await signIn(page)
  await publishContractTemplate(page)
  for (const [index, name] of names.entries()) {
    await nav.getByRole('link', { name: 'Candidates' }).click()
    await page.getByRole('button', { name: 'New candidate' }).click()
    const sheet = page.getByRole('dialog', { name: 'New candidate' })
    await fillNewCandidate(sheet, { name, email: `e2e-nav-${index}-${suffix}@example.com`, role: 'Cleaner', review: true })
    await sheet.getByRole('button', { name: 'Create candidate' }).click()
    const created = page.getByRole('dialog', { name: 'Candidate created' })
    const link = created.getByLabel('Submission link')
    await expect(link).toBeVisible()
    const token = new URL(await link.inputValue()).pathname.split('/').pop()!
    await created.getByRole('button', { name: 'Done' }).click()
    await completeAndSubmit(request, token)
  }

  // AC-47.5 / AC-47.7: the list holds as many people as the task counted, under the filter's name.
  await nav.getByRole('link', { name: 'Dashboard' }).click()
  const task = page.getByRole('region', { name: 'Onboarding' }).getByRole('link', { name: /Candidates to review/ })
  const count = Number(await task.locator('[data-slot="task-count"]').innerText())
  expect(count).toBeGreaterThanOrEqual(2)
  await task.click()
  await expect(page).toHaveURL(/\/app\/candidates\?status=PendingReview$/)
  const rows = page.getByRole('row').filter({ has: page.getByRole('cell') })
  // One page holds at most 50; the filter's name carries the whole count.
  const onPage = Math.min(count, 50)
  await expect(rows).toHaveCount(onPage)
  await expect(rows.filter({ hasText: 'Pending review' })).toHaveCount(onPage)
  for (const name of names) await expect(page.getByRole('link', { name })).toBeVisible()
  await expect(page.getByRole('status').filter({ hasText: `Pending review · ${count}` })).toBeVisible()

  await page.getByRole('button', { name: 'Remove filter' }).click()
  await expect(page).toHaveURL(/\/app\/candidates$/)

  // AC-47.16 / AC-47.17: tab and search, then a click on the row, then Back.
  const tabs = page.getByRole('navigation', { name: 'Status filter' })
  await tabs.getByRole('button', { name: /^Needs you/ }).click()
  await page.getByRole('searchbox', { name: 'Search candidates' }).fill(suffix)
  await expect(rows).toHaveCount(2)
  await rows.filter({ hasText: names[0] }).getByRole('cell', { name: 'Cleaner' }).click()
  await expect(page.getByRole('heading', { name: names[0] })).toBeVisible()
  await expect(page).toHaveTitle(`${names[0]} · CoreSuite`)

  await page.goBack()
  await expect(page).toHaveURL(/\/app\/candidates\?tab=needs-you$/)
  await expect(page.getByRole('searchbox', { name: 'Search candidates' })).toHaveValue(suffix)
  await expect(rows).toHaveCount(2)

  // AC-47.16: a reload straight after typing keeps the last keystrokes, and the text stays out of the URL.
  await page.getByRole('searchbox', { name: 'Search candidates' }).fill(names[1])
  await page.reload()
  await expect(page.getByRole('searchbox', { name: 'Search candidates' })).toHaveValue(names[1])
  await expect(rows).toHaveCount(1)
  await expect(page).toHaveURL(/\/app\/candidates\?tab=needs-you$/)
})
