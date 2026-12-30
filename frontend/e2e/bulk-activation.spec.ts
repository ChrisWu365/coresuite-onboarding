import { expect, test } from '@playwright/test'
import { reachReadyForActivation } from './support/onboard-worker'
import { signIn } from './support/sign-in'

test('AC-62.1 AC-62.6 AC-62.9 AC-62.13 the admin activates two ready candidates in one step', async ({ page, request }) => {
  // Two candidates go through the whole portal first.
  test.slow()
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const workers = [1, 2].map((n) => ({ name: `E2E Activate ${n} ${suffix}`, email: `e2e-activate-${n}-${suffix}@example.com`, role: 'Packer' }))

  await signIn(page)
  for (const worker of workers) await reachReadyForActivation(page, request, worker)

  const nav = page.getByRole('navigation', { name: 'Main' })
  await nav.getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('searchbox', { name: 'Search candidates' }).fill(suffix)
  // Straight after typing: the box stays off until the rows are those of the search, so nobody else is ticked.
  await page.getByRole('checkbox', { name: 'Select everyone on this page who is ready to activate' }).check()
  const bar = page.getByRole('region', { name: 'Selection' })
  await expect(bar.getByRole('status')).toHaveText('2 people selected')

  await bar.getByRole('button', { name: 'Activate', exact: true }).click()
  const dialog = page.getByRole('dialog', { name: 'Activate candidates' })
  await expect(dialog.getByText('2 people will be activated.', { exact: true })).toBeVisible()
  await dialog.getByRole('button', { name: 'Activate 2 people', exact: true }).click()
  await expect(dialog.getByText('2 people were activated.', { exact: true })).toBeVisible()
  await dialog.getByRole('button', { name: 'Done' }).click()

  // Nobody is selected any more.
  await expect(bar).toBeHidden()
  await nav.getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(suffix)
  for (const worker of workers) await expect(page.getByRole('link', { name: worker.name, exact: true })).toBeVisible()
})
