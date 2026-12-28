import { expect, test, type Page } from '@playwright/test'
import { signOut as chooseSignOut } from './support/menus'
import { adminCredentials, signIn } from './support/sign-in'

// These specs end the admin's other sessions and the saved trust cookie: a password change changes the security stamp
// (AC-32.15). So they run in their own project that depends on the main one and therefore runs last (playwright.config.ts),
// and start from a browser without any cookie, so a failure here cannot break another spec.
test.use({ storageState: { cookies: [], origins: [] } })

async function signOut(page: Page) {
  await page.goto('/')
  await chooseSignOut(page)
  await expect(page).toHaveURL(/\/account\/login/)
}

async function changePassword(page: Page, current: string, next: string) {
  await page.goto('/account/security')
  await page.getByRole('link', { name: 'Change password' }).click()
  await page.getByLabel('Current password', { exact: true }).fill(current)
  await page.getByLabel('New password', { exact: true }).fill(next)
  await page.getByLabel('Confirm new password', { exact: true }).fill(next)
  await page.getByRole('button', { name: 'Change password' }).click()
  await expect(page.getByText('Password changed').first()).toBeVisible()
}

test('AC-38.13 the admin signs in with a password and a code, and signs out', async ({ page }) => {
  // No trust cookie here, so the two-factor page must show: signIn() types the code from the key the setup project saved.
  await signIn(page, { trust: false })
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  await expect(page.getByText(adminCredentials().email)).toBeVisible()
  await signOut(page)
})

test('AC-32.14 the admin changes the password, signs out and signs in with the new one', async ({ page, browser }) => {
  test.setTimeout(240_000) // three sign-ins, each may wait up to 30 s for a fresh code
  const { password } = adminCredentials()
  const changed = `${password}-changed-${Date.now()}`
  let current = password

  try {
    await signIn(page, { trust: false })
    await changePassword(page, password, changed)
    current = changed

    await signOut(page)
    // The old password no longer works; the new one does, with a code.
    await signIn(page, { password: changed, trust: false })
    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  } finally {
    // Later runs and specs sign in with ADMIN_PASSWORD, so the password goes back whatever happened above.
    if (current !== password) {
      // A new browser context, not clearCookies(): the app keeps its tokens in session storage, so after clearing cookies it
      // still opens signed in, without the account cookie /account/security needs, and the restore never reaches the form.
      const fresh = await browser.newContext()
      try {
        const restore = await fresh.newPage()
        await signIn(restore, { password: current, trust: false })
        await changePassword(restore, current, password)
      } finally {
        await fresh.close()
      }
    }
  }
})
