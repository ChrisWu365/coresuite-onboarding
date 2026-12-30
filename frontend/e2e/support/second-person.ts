import { randomUUID } from 'node:crypto'
import { expect, type Browser, type Page } from '@playwright/test'
import { linkIn, waitForEmail } from './mailbox'
import { passTwoFactor, setUpTwoFactor, submitPassword, unusedStep } from './sign-in'
import { codeForStep } from './totp'

/** Someone who joined by invitation, with a browser of their own. */
export type SecondPerson = {
  page: Page
  email: string
  /** The path of the invitation link, used by now. */
  link: string
  /** Signs in again from the start page, with the password and a fresh code. */
  signIn: () => Promise<void>
  close: () => Promise<void>
}

/** As a member who may invite: sends the invitation from the Members page. */
export async function inviteMember(page: Page, { email, role }: { email: string; role: string }) {
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Members' }).click()
  await page.getByRole('button', { name: 'Invite member' }).click()
  const dialog = page.getByRole('dialog', { name: 'Invite member' })
  await dialog.getByLabel('Email').fill(email)
  await dialog.getByLabel('Role').selectOption({ label: role })
  await dialog.getByRole('button', { name: 'Send invitation' }).click()
  await expect(dialog).toBeHidden()
  await expect(page.getByText('Invitation sent', { exact: true })).toBeVisible()
}

/**
 * Follows the invitation in the mailbox as a person without an account: password, two-factor set-up, "You joined", and on into
 * the company. Ends on its dashboard. The test calls `close` when it is done.
 */
export async function joinByInvitation(browser: Browser, baseURL: string | undefined, email: string): Promise<SecondPerson> {
  const link = linkIn(await waitForEmail(email, /^You are invited to join /))
  const password = `Aa1!${randomUUID()}`
  // Without a storage state of its own the context would get the admin's trust cookie from the project settings.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, storageState: { cookies: [], origins: [] } })
  const page = await context.newPage()
  let key = ''
  let lastStep = 0
  const remember = (nextKey: string, step: number) => {
    key = nextKey
    lastStep = step
  }
  const nextCode = async () => {
    lastStep = await unusedStep(lastStep)
    return codeForStep(key, lastStep)
  }

  try {
    await page.goto(link)
    await expect(page.getByRole('heading', { name: /^Join .+ on CoreSuite$/ })).toBeVisible()
    await expect(page.getByText(email, { exact: true })).toBeVisible()
    await page.getByLabel('Choose a password', { exact: true }).fill(password)
    await page.getByLabel('Confirm password', { exact: true }).fill(password)
    await page.getByRole('button', { name: 'Create account and join' }).click()
    await setUpTwoFactor(page, remember)
    await expect(page.getByRole('heading', { name: /^You joined / })).toBeVisible()
    await page.getByRole('link', { name: 'Open CoreSuite' }).click()
    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  } catch (error) {
    await context.close()
    throw error
  }

  return {
    page,
    email,
    link,
    signIn: async () => {
      await page.goto('/')
      await submitPassword(page, password, email)
      await passTwoFactor(page, { trust: false, code: nextCode })
      await expect(page).toHaveURL(/\/app$/)
    },
    close: () => context.close(),
  }
}
