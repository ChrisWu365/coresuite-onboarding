import { expect, test, type Page } from '@playwright/test'
import { signIn } from './support/sign-in'

// The table row whose name cell is exactly `name`.
function siteRow(page: Page, name: string) {
  return page.getByRole('row').filter({ has: page.getByRole('cell', { name, exact: true }) })
}

test('the admin creates, edits and deactivates a site, then finds it under "Show inactive"', async ({ page }) => {
  // The database is shared and never reset, and site names are unique: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Site ${suffix}`
  const renamed = `E2E Renamed ${suffix}`

  await signIn(page)
  await expect(page).toHaveURL(/\/app$/)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' }).click()
  await expect(page.getByRole('heading', { name: 'Sites' })).toBeVisible()

  // Create, from the primary action in the header.
  await page.getByRole('button', { name: 'New site' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New site' })
  await createSheet.getByLabel('Name').fill(name)
  await createSheet.getByLabel('Address').fill('1 Queen Street, Auckland')
  await createSheet.getByRole('button', { name: 'Create site' }).click()
  await expect(createSheet).toBeHidden()

  const row = siteRow(page, name)
  await expect(row).toBeVisible()
  await expect(row.getByText('1 Queen Street, Auckland')).toBeVisible()
  await expect(row.getByText('Active', { exact: true })).toBeVisible()

  // Edit: the form opens with the current values.
  await page.getByRole('button', { name: `Edit ${name}`, exact: true }).click()
  const editSheet = page.getByRole('dialog', { name: 'Edit site' })
  await expect(editSheet.getByLabel('Name')).toHaveValue(name)
  await editSheet.getByLabel('Name').fill(renamed)
  await editSheet.getByRole('button', { name: 'Save changes' }).click()
  await expect(editSheet).toBeHidden()

  const renamedRow = siteRow(page, renamed)
  await expect(renamedRow).toBeVisible()
  await expect(row).toHaveCount(0)

  // AC-24.15: the detail shows who works there and offers the assignment from its card.
  await renamedRow.getByRole('link', { name: renamed }).click()
  await expect(page.getByRole('heading', { name: renamed })).toBeVisible()
  await expect(page.getByText('0 active')).toBeVisible()
  await expect(page.getByRole('region', { name: 'Assignments' }).getByRole('button', { name: 'Assign employee' })).toBeVisible()
  await page.getByRole('navigation', { name: 'Breadcrumb' }).getByRole('link', { name: 'Sites' }).click()
  await expect(renamedRow).toBeVisible()

  // Deactivate: the site leaves the default list.
  await page.getByRole('button', { name: `Deactivate ${renamed}`, exact: true }).click()
  await expect(renamedRow).toHaveCount(0)

  // "Show inactive" brings it back, marked inactive and ready to be activated again.
  await page.getByRole('switch', { name: 'Show inactive' }).click()
  await expect(renamedRow).toBeVisible()
  await expect(renamedRow.getByText('Inactive', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: `Activate ${renamed}`, exact: true })).toBeVisible()
})
