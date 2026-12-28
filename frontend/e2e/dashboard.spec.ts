import { expect, test } from '@playwright/test'
import { completeAndSubmit, fillNewCandidate, approveAndGenerate, publishContractTemplate } from './support/candidate'
import { signIn } from './support/sign-in'

test('the dashboard shows the workforce, the task lists, the site allocation and the activity, and a task item links through', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names, and the lists show only the oldest three names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Dashboard Worker ${suffix}`
  const siteName = `E2E Dashboard Site ${suffix}`
  const nav = page.getByRole('navigation', { name: 'Main' })

  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  // AC-23.1 / AC-23.2: four tiles, each linking to its list.
  const workforce = page.getByRole('region', { name: 'Workforce' })
  for (const tile of ['Active', 'Onboarding', 'Offboarding', 'Not assigned to a site']) {
    await expect(workforce.getByRole('link', { name: new RegExp(`^${tile}\\s*\\d`) })).toBeVisible()
  }
  await expect(workforce.getByRole('link', { name: /^Not assigned to a site/ })).toHaveAttribute('href', '/app/employees?status=Active&site=none')
  await expect(page.getByRole('region', { name: 'Onboarding' })).toBeVisible()
  await expect(page.getByRole('region', { name: 'Contracts & compliance' })).toBeVisible()

  // AC-23.8: a new site is listed in the site allocation.
  await nav.getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const siteSheet = page.getByRole('dialog', { name: 'New site' })
  await siteSheet.getByLabel('Name').fill(siteName)
  await siteSheet.getByRole('button', { name: 'Create site' }).click()
  await expect(siteSheet).toBeHidden()

  // AC-23.3 / AC-23.10: a candidate who submitted waits for review: the item and the sidebar badge say so.
  await publishContractTemplate(page)
  await nav.getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, { name: candidateName, email: `e2e-dashboard-${suffix}@example.com`, role: 'Cleaner', review: true })
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await completeAndSubmit(request, token)

  await nav.getByRole('link', { name: 'Dashboard' }).click()
  const siteRow = page.getByRole('region', { name: 'Site allocation' }).getByRole('listitem').filter({ hasText: siteName })
  await expect(siteRow.locator('[data-slot="site-count"]')).toHaveText('0')
  await expect(nav.getByRole('link', { name: /^Candidates/ }).locator('[data-slot="nav-count"]')).toHaveText(/^[1-9]\d* waiting$/)
  const toReview = page.getByRole('region', { name: 'Onboarding' }).getByRole('link', { name: /Candidates to review/ })
  await expect(toReview).toBeVisible()

  // The item opens the candidates waiting for review; the candidate is approved from there.
  // AC-47.4 / AC-47.5: with one person the item opens them; with more (left by other runs), the list of those people.
  // The count is current: the new site's row above shows that the overview has been read again.
  const count = Number(await toReview.locator('[data-slot="task-count"]').innerText())
  await toReview.click()
  if (count === 1) {
    await expect(page).toHaveURL(/\/app\/candidates\/[0-9a-f-]{36}$/)
  } else {
    await expect(page).toHaveURL(/\/app\/candidates\?status=PendingReview$/)
    await page.getByRole('link', { name: candidateName }).click()
  }
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  await approveAndGenerate(page)

  // AC-23.9: the approval is among the latest five events, written as a sentence, with a relative time.
  await nav.getByRole('link', { name: 'Dashboard' }).click()
  const activity = page.getByRole('region', { name: 'Recent activity' })
  // Approving writes several audit rows for the candidate; the "Approved" one reads "<name> was approved".
  await expect(activity.getByRole('listitem').filter({ hasText: `${candidateName} was approved` }).first()).toContainText(/\d+(m|h|d)$|now$/)
  await expect(activity.getByRole('listitem')).toHaveCount(5)
  await expect(activity.getByText('View all')).toBeHidden()
})
