import { expect, test, type Page } from '@playwright/test'
import { signIn } from './support/sign-in'

async function createSite(page: Page, name: string) {
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(name)
  await sheet.getByLabel('Address').fill('1 Queen Street, Auckland')
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()
}

test('AC-59.8 AC-59.9 AC-59.15 AC-59.16 a member finds a site from any page and opens it or its list', async ({ page }) => {
  // The database is shared and never reset: every run needs its own names. Six sites, so that the box offers the list.
  const prefix = `E2E Find ${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const names = [1, 2, 3, 4, 5, 6].map((n) => `${prefix} Yard ${n}`)
  const first = names[0]

  await signIn(page)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await menu.getByRole('link', { name: 'Sites' }).click()
  await expect(page.getByRole('heading', { name: 'Sites' })).toBeVisible()
  for (const name of names) await createSite(page, name)
  await menu.getByRole('link', { name: 'Dashboard' }).click()
  await expect(page).toHaveURL(/\/app$/)

  const button = page.getByRole('complementary').getByRole('button', { name: 'Search' })
  const box = page.getByRole('dialog', { name: 'Search' })
  const field = box.getByRole('combobox')

  // Escape gives the focus back to where it was.
  await button.click()
  await expect(field).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(box).toBeHidden()
  await expect(button).toBeFocused()

  // The shortcut, then Enter on the first result.
  await page.keyboard.press('Control+/')
  await expect(field).toBeFocused()
  await field.pressSequentially(first)
  await expect(box.getByRole('option', { name: new RegExp(first) })).toBeVisible()
  await expect(box.getByRole('listbox')).toHaveAttribute('aria-busy', 'false')
  await field.press('Enter')
  await expect(box).toBeHidden()
  await expect(page.getByRole('heading', { name: first })).toBeVisible()

  // A click straight after typing opens the row seen, while the newer answer is still on its way.
  await button.click()
  await expect(field).toBeFocused()
  await field.pressSequentially(`${prefix} Yard`)
  const second = box.getByRole('option', { name: new RegExp(names[1]) })
  await expect(second).toBeVisible()
  await expect(field).toBeFocused()
  await field.pressSequentially(' ')
  await field.pressSequentially('2')
  await second.click()
  await expect(box).toBeHidden()
  await expect(page.getByRole('heading', { name: names[1] })).toBeVisible()

  // The list takes the text over in its field, never in the address.
  await button.click()
  await expect(field).toBeFocused()
  await field.fill(prefix)
  await box.getByRole('option', { name: 'Show 6 sites' }).click()
  await expect(box).toBeHidden()
  await expect(page.getByRole('searchbox')).toHaveValue(prefix)
  await expect(page).toHaveURL(/\/app\/sites$/)
  await expect(page.getByRole('cell', { name: first, exact: true })).toBeVisible()
})
