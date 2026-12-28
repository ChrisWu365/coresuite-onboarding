import { expect, test } from '@playwright/test'
import { openPlatformAdmin, workspaceMenu } from './support/menus'
import { onboardWorker } from './support/onboard-worker'
import { passTwoFactor, signIn, storageStatePath, submitPassword } from './support/sign-in'

test('AC-45.22 a signed-out user opens the link of an employee, signs in and lands on that employee', async ({ page, request, browser, baseURL }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const name = `E2E Linked ${suffix}`
  await signIn(page)
  const id = await onboardWorker(page, request, { name, email: `e2e-linked-${suffix}@example.com`, role: 'Cleaner' })

  // A new context has no session (the app keeps its tokens in session storage); it has the trust cookie only.
  const signedOut = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, storageState: storageStatePath })
  try {
    const visitor = await signedOut.newPage()
    await visitor.goto(`/app/employees/${id}`)
    await submitPassword(visitor)
    const employee = visitor.getByRole('heading', { name })
    await passTwoFactor(visitor, { landing: employee })

    await expect(employee).toBeVisible()
    await expect(visitor).toHaveURL(new RegExp(`/app/employees/${id}$`))
  } finally {
    await signedOut.close()
  }
})

test('AC-45.22 AC-45.11 an administrator goes from the company workspace to the platform console and back to the same company', async ({ page }) => {
  await signIn(page)
  const name = (await workspaceMenu(page).getAttribute('title')) ?? ''
  expect(name).not.toBe('')

  await openPlatformAdmin(page)
  await expect(page).toHaveURL(/\/platform$/)
  await expect(page.getByRole('navigation', { name: 'Main' })).toHaveCount(0)

  await page.getByRole('link', { name: `Back to ${name}` }).click()
  await expect(page).toHaveURL(/\/app$/)
  await expect(page.getByRole('button', { name: `Workspace: ${name}. Switch workspace` })).toBeVisible()
})
