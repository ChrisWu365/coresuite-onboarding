import { expect, test } from '@playwright/test'
import { startDateInTwoWeeks } from './support/candidate'
import { reachReadyForActivation } from './support/onboard-worker'
import { signIn } from './support/sign-in'

// AC-48.22 (second journey), with AC-48.9 to 48.12. Two people are ready, so there is always a next one to open.
test('AC-48.22 HR activates a worker, assigns a site from the message and opens the next candidate', async ({ page, request }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const first = `E2E Activate First ${suffix}`
  const second = `E2E Activate Second ${suffix}`
  const site = `E2E Message Site ${suffix}`
  await signIn(page)

  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(site)
  await sheet.getByLabel('Address').fill('1 Queen Street, Auckland')
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()

  const id = await reachReadyForActivation(page, request, { name: first, email: `e2e-first-activate-${suffix}@example.com`, role: 'Cleaner' })
  await reachReadyForActivation(page, request, { name: second, email: `e2e-second-activate-${suffix}@example.com`, role: 'Cleaner' })
  await page.goto(`/app/candidates/${id}`)
  await page.getByRole('button', { name: 'Activate worker' }).click()
  await page.getByRole('dialog', { name: 'Activate worker' }).getByRole('button', { name: 'Activate worker' }).click()

  const message = page.getByRole('status').filter({ hasText: `${first} is now an active employee` })
  await expect(message).toBeVisible()
  await expect(page).toHaveURL(/\/app\/employees\/[0-9a-f-]{36}$/)
  await page.reload()
  await expect(message).toBeVisible() // AC-48.12

  await message.getByRole('button', { name: 'Assign to a site' }).click()
  const assign = page.getByRole('dialog', { name: 'Assign to a site' })
  await assign.getByLabel('Site', { exact: true }).selectOption({ label: site })
  // Not before the employee's own start date, which the invite puts two weeks ahead.
  await assign.getByLabel('Start date').fill(startDateInTwoWeeks())
  await assign.getByRole('button', { name: 'Assign', exact: true }).click()
  await expect(assign).toBeHidden()
  await expect(page.getByRole('region', { name: 'Site assignments' }).getByRole('row', { name: new RegExp(site) })).toBeVisible()
  await expect(message).toBeVisible()
  await expect(message.getByRole('button', { name: 'Assign to a site' })).toHaveCount(0)

  // The one who has waited longest may be left over from another spec: it is someone else, ready to be activated.
  await message.getByRole('link', { name: /^Next candidate to activate \(\d+\)$/ }).click()
  await expect(page).toHaveURL(/\/app\/candidates\/[0-9a-f-]{36}$/)
  // The button first: it shows only once the candidate has loaded, so the missing name is not just an empty page.
  await expect(page.getByRole('button', { name: 'Activate worker' })).toBeVisible()
  await expect(page.getByRole('heading', { name: first })).toHaveCount(0)
})
