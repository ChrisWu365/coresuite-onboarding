import { mkdir, readFile, writeFile } from 'node:fs/promises'
import path from 'node:path'
import { expect, type Locator, type Page } from '@playwright/test'
import { codeForStep, STEP_SECONDS, stepAt } from './totp'

// Every member signs in with two-factor (AC-32.1, AC-38.13). The setup project (auth.setup.ts) turns it on for the seeded
// admin and saves the key here; this file is the one place that knows how to pass the password and the code steps.
export const authDir = path.join(process.cwd(), 'e2e', '.auth') // gitignored
export const storageStatePath = path.join(authDir, 'admin.json')
const keyFile = path.join(authDir, 'totp-key.txt')
const stepFile = path.join(authDir, 'last-step.txt')

/** The seeded admin's credentials from the environment; never printed. */
export function adminCredentials() {
  const email = process.env.ADMIN_EMAIL
  const password = process.env.ADMIN_PASSWORD
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
  return { email, password }
}

export async function saveKey(key: string) {
  await mkdir(authDir, { recursive: true })
  await writeFile(keyFile, key)
}

/** Records a step as used; the setup project calls it for the code it types itself. */
export const recordStep = (step: number) => writeFile(stepFile, String(step))

/** The current 30-second step, or the next one when `lastStep` is used up: the server refuses a step it has accepted before. */
export async function unusedStep(lastStep: number): Promise<number> {
  const now = stepAt(Date.now())
  if (now > lastStep) return now
  const step = lastStep + 1
  // A little after the boundary, so the server's clock has crossed it too.
  await new Promise((resolve) => setTimeout(resolve, Math.max(0, step * STEP_SECONDS * 1000 + 500 - Date.now())))
  return step
}

/**
 * The admin's code for the next unused step. Specs may run in one or several processes, so the last step used is kept in a file,
 * not in memory. The step is written before the code is typed, so a code the server refused is never reused.
 */
export async function nextCode(): Promise<string> {
  const key = (await readFile(keyFile, 'utf8').catch(() => '')).trim()
  if (!key) throw new Error('No two-factor key saved: run the "setup" project first (e2e/auth.setup.ts).')
  const lastStep = Number((await readFile(stepFile, 'utf8').catch(() => '0')).trim()) || 0
  const step = await unusedStep(lastStep)
  await recordStep(step)
  return codeForStep(key, step)
}

const loginHeading = (page: Page) => page.getByRole('heading', { name: 'Sign in to CoreSuite' })
const codeHeading = (page: Page) => page.getByRole('heading', { name: 'Enter your code' })
const homeHeading = (page: Page) => page.getByRole('heading', { name: 'Dashboard' })

/**
 * On "Set up two-factor sign-in": turns it on from the key the page shows, the same thing a member does, stores the recovery codes
 * and goes on. `remember` gets the key and the step of the first code before it is sent: a later sign-in must use a later step.
 */
export async function setUpTwoFactor(page: Page, remember: (key: string, step: number) => Promise<void> | void) {
  await expect(page.getByRole('heading', { name: 'Set up two-factor sign-in' })).toBeVisible()
  // The key is text on the page (in groups of four), or the value of a read-only field.
  const field = page.getByLabel('Setup key')
  const key = ((await field.textContent()) || (await field.inputValue())).replaceAll(/\s/g, '')
  expect(key).toMatch(/^[A-Z2-7]+$/i)
  const step = stepAt(Date.now())
  await remember(key, step)
  await page.getByLabel('Code', { exact: true }).fill(codeForStep(key, step))
  await page.getByRole('button', { name: 'Turn on two-factor sign-in' }).click()
  await expect(page.getByRole('heading', { name: 'Your recovery codes' })).toBeVisible()
  await page.getByLabel('I have stored my recovery codes').check()
  await page.getByRole('link', { name: 'Continue to CoreSuite' }).click()
}

type TwoFactorOptions = { trust?: boolean; landing?: Locator; /** Whose code; the admin's by default. */ code?: () => Promise<string> }

/** Enters a code when the "Enter your code" page shows; does nothing when the trust cookie let the member through. */
export async function passTwoFactor(page: Page, { trust = true, landing = homeHeading(page), code = nextCode }: TwoFactorOptions = {}) {
  await codeHeading(page).or(landing).first().waitFor()
  if (!(await codeHeading(page).isVisible())) return
  await page.getByLabel('Code', { exact: true }).fill(await code())
  if (trust) await page.getByLabel('Trust this browser for 30 days').check()
  await page.getByRole('button', { name: 'Verify' }).click()
}

/** Fills the login page with the given password and email (default: the admin's). */
export async function submitPassword(page: Page, password = adminCredentials().password, email = adminCredentials().email) {
  await expect(loginHeading(page)).toBeVisible()
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

/**
 * Signs the seeded admin in from the app's start page: password when the login page shows (a saved session needs none),
 * then a code when the two-factor page shows (the saved trust cookie skips it).
 */
export async function signIn(page: Page, options: { password?: string; trust?: boolean } = {}) {
  await page.goto('/')
  await loginHeading(page).or(codeHeading(page)).or(homeHeading(page)).first().waitFor()
  if (await loginHeading(page).isVisible()) await submitPassword(page, options.password)
  await passTwoFactor(page, options)
  await expect(page).toHaveURL(/\/app$/)
}
