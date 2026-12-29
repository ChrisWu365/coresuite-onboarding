import { expect, test } from '@playwright/test'
import { createCompany, openCompanies, openDeleteDialog } from './support/companies'
import { openPlatformAdmin } from './support/menus'
import { nextCode, signIn } from './support/sign-in'

// AC-60.1, AC-60.2, AC-60.4, AC-60.7, AC-60.8. The stack sends no email, so a new company cannot get a member here (the owner
// invitation is refused with 502): what its members see (AC-60.5, AC-60.6) is covered by component and integration tests.
test('AC-60.1 AC-60.7 the administrator closes a company for deletion, cancels it, and the first company keeps working', async ({ page }) => {
  // A code counts once, so the test may wait for the next 30-second steps.
  test.slow()
  const name = `E2E Leaver ${Date.now()}-${Math.floor(Math.random() * 10_000)}`

  await signIn(page)
  await openPlatformAdmin(page)
  await createCompany(page, name)
  const { dialog, typedName, code, confirm } = await openDeleteDialog(page, name)

  // AC-60.2: a wrong name uses up no code, so any six digits do.
  await typedName.fill(`${name} x`)
  await code.fill('000000')
  await confirm.click()
  await expect(typedName).toHaveAttribute('aria-invalid', 'true')

  // A wrong code: the next real one with its digits shifted.
  const unused = await nextCode()
  await typedName.fill(name)
  await code.fill(unused.replace(/\d/g, (digit) => String((Number(digit) + 5) % 10)))
  await expect(confirm).toBeEnabled()
  await confirm.click()
  await expect(code).toHaveAttribute('aria-invalid', 'true')

  await code.fill(await nextCode())
  await expect(confirm).toBeEnabled()
  await confirm.click()
  await expect(dialog).toBeHidden()

  // AC-60.4, AC-60.8: the day, and no other change.
  await expect(page.getByText('The company is closed')).toBeVisible()
  await expect(page.getByText(/^This company is deleted on /)).toBeVisible()
  await expect(page.getByRole('button', { name: 'Rename' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Change status' })).toHaveCount(0)

  await openCompanies(page)
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name, exact: true }) })
  await expect(row.getByText('Leaving', { exact: true })).toBeVisible()
  await expect(row.getByText(/^Deleted on /)).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Deleted companies' })).toBeVisible()

  // The other company is unaffected.
  await page.getByRole('link', { name: /^Back to / }).click()
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Members' }).click()
  await expect(page.getByRole('heading', { name: 'Members', level: 1 })).toBeVisible()

  // AC-60.7: cancelled without a code; the company is as before.
  await openPlatformAdmin(page)
  await page.getByRole('link', { name, exact: true }).click()
  await page.getByRole('button', { name: 'Cancel the deletion' }).click()
  await page.getByRole('dialog', { name: 'Cancel the deletion?' }).getByRole('button', { name: 'Cancel the deletion' }).click()
  await expect(page.getByText('The deletion is cancelled')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Rename' })).toBeVisible()
  await expect(page.getByRole('heading', { name, level: 1 }).locator('..').getByText('Trial', { exact: true })).toBeVisible()
})
