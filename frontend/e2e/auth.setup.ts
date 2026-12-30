import { writeFile } from 'node:fs/promises'
import { type BrowserContext, expect, test as setup } from '@playwright/test'
import { adminCredentials, passTwoFactor, recordStep, saveKey, setUpTwoFactor, signIn, storageStatePath, submitPassword } from './support/sign-in'

// AC-38.13: signs the seeded admin in once and sets up two-factor from the key the page shows (the same thing a member does),
// then saves a browser state that carries only the "trust this browser" cookie, so the other specs start from the login
// page and need a code only when that cookie is refused. Runs again on a stack that already has two-factor (the second half
// of the restore run): it then signs in with the saved key.
setup('the admin turns on two-factor sign-in and the trust cookie is saved', async ({ page, context, browser }) => {
  // Two sign-ins with codes: the second waits for the next 30-second step, as the server accepts each step once (AC-38.5).
  setup.slow()
  adminCredentials()
  await page.goto('/')
  await submitPassword(page)

  const setUp = page.getByRole('heading', { name: 'Set up two-factor sign-in' })
  const enterCode = page.getByRole('heading', { name: 'Enter your code' })
  await setUp.or(enterCode).first().waitFor()

  if (await setUp.isVisible()) {
    // nextCode() reads both files.
    await setUpTwoFactor(page, async (key, step) => {
      await saveKey(key)
      await recordStep(step)
    })
    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
    // Start over in a new browser context, to receive the trust cookie through a real second-step sign-in. Clearing the
    // cookies is not enough: the app keeps its tokens in session storage and would still be signed in.
    const fresh = await browser.newContext()
    try {
      await signIn(await fresh.newPage())
      await saveTrustCookie(await fresh.storageState())
    } finally {
      await fresh.close()
    }
    return
  }

  await passTwoFactor(page)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  await saveTrustCookie(await context.storageState())
})

// Only the trust cookie stays: a saved session would make "an unauthenticated visitor" specs meaningless.
async function saveTrustCookie(state: Awaited<ReturnType<BrowserContext['storageState']>>) {
  const kept = state.cookies.filter((cookie) => /TwoFactorRememberMe/i.test(cookie.name))
  expect(kept.length, 'the trust-this-browser cookie was not set').toBeGreaterThan(0)
  await writeFile(storageStatePath, JSON.stringify({ cookies: kept, origins: [] }))
}
