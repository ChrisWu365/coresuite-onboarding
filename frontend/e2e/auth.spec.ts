import { expect, test, type Page } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

async function submitLogin(page: Page, withPassword: string) {
  await expect(page.getByRole('heading', { name: 'Sign in to CoreSuite' })).toBeVisible()
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(withPassword)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

test('an unauthenticated visitor is sent to the login page', async ({ page }) => {
  await page.goto('/')
  await expect(page).toHaveURL(/\/account\/login/)
})

test('a wrong password is rejected without saying whether the account exists', async ({ page }) => {
  await page.goto('/')
  await submitLogin(page, `${password}-wrong`)
  await expect(page.getByText('Invalid email or password.')).toBeVisible()
  await expect(page).toHaveURL(/\/account\/login/)
})

test('the admin signs in, sees the shell with their identity, and signs out', async ({ page }) => {
  await page.goto('/')
  await submitLogin(page, password!)

  // Code + PKCE exchange happens in the SPA callback, then the guard lets the shell render.
  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' })).toBeVisible()
  // The email comes from GET /api/admin/me, so this also proves the bearer token is attached and accepted.
  await expect(page.getByText(email!)).toBeVisible()
  // AC-31.1 / AC-31.16 / AC-31.17: the seeded administrator is the Owner of the company, and the panel names the role there.
  await expect(page.getByRole('complementary').getByText('Owner', { exact: true })).toBeVisible()

  await page.getByRole('button', { name: 'Sign out' }).click()
  // The server session is gone too: the guard has to ask for credentials again.
  await expect(page).toHaveURL(/\/account\/login/)
  await expect(page.getByRole('heading', { name: 'Sign in to CoreSuite' })).toBeVisible()
})
