import { expect, test } from '@playwright/test'
import { signOut } from './support/menus'
import { adminCredentials, signIn, submitPassword } from './support/sign-in'

test('an unauthenticated visitor is sent to the login page', async ({ page }) => {
  await page.goto('/')
  await expect(page).toHaveURL(/\/account\/login/)
})

test('a wrong password is rejected without saying whether the account exists', async ({ page }) => {
  await page.goto('/')
  await submitPassword(page, `${adminCredentials().password}-wrong`)
  await expect(page.getByText('Invalid email or password.')).toBeVisible()
  await expect(page).toHaveURL(/\/account\/login/)
})

test('the admin signs in, sees the shell with their identity, and signs out', async ({ page }) => {
  await signIn(page)

  // Code + PKCE exchange happens in the SPA callback, then the guard lets the shell render.
  await expect(page).toHaveURL(/\/app$/)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' })).toBeVisible()
  // The email comes from GET /api/admin/me, so this also proves the bearer token is attached and accepted.
  await expect(page.getByText(adminCredentials().email)).toBeVisible()
  // AC-31.1 / AC-31.16 / AC-31.17: the seeded administrator is the Owner of the company, and the panel names the role there.
  await expect(page.getByRole('complementary').getByText('Owner', { exact: true })).toBeVisible()

  await signOut(page)
  // The server session is gone too: the guard has to ask for credentials again.
  await expect(page).toHaveURL(/\/account\/login/)
  await expect(page.getByRole('heading', { name: 'Sign in to CoreSuite' })).toBeVisible()
})
