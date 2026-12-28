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

/**
 * The code for the next unused 30-second step. The server refuses a step it has accepted before, and specs may run in
 * one or several processes, so the last step used is kept in a file, not in memory; when the current step is used up,
 * this waits for the next one. The step is written before the code is typed, so a code the server refused is never reused.
 */
export async function nextCode(): Promise<string> {
  const key = (await readFile(keyFile, 'utf8').catch(() => '')).trim()
  if (!key) throw new Error('No two-factor key saved: run the "setup" project first (e2e/auth.setup.ts).')
  const lastStep = Number((await readFile(stepFile, 'utf8').catch(() => '0')).trim()) || 0
  let step = stepAt(Date.now())
  if (step <= lastStep) {
    step = lastStep + 1
    // A little after the boundary, so the server's clock has crossed it too.
    await new Promise((resolve) => setTimeout(resolve, Math.max(0, step * STEP_SECONDS * 1000 + 500 - Date.now())))
  }
  await recordStep(step)
  return codeForStep(key, step)
}

const loginHeading = (page: Page) => page.getByRole('heading', { name: 'Sign in to CoreSuite' })
const codeHeading = (page: Page) => page.getByRole('heading', { name: 'Enter your code' })
const homeHeading = (page: Page) => page.getByRole('heading', { name: 'Dashboard' })

/** Enters a code when the "Enter your code" page shows; does nothing when the trust cookie let the member through. */
export async function passTwoFactor(page: Page, { trust = true, landing = homeHeading(page) }: { trust?: boolean; landing?: Locator } = {}) {
  await codeHeading(page).or(landing).first().waitFor()
  if (!(await codeHeading(page).isVisible())) return
  await page.getByLabel('Code', { exact: true }).fill(await nextCode())
  if (trust) await page.getByLabel('Trust this browser for 30 days').check()
  await page.getByRole('button', { name: 'Verify' }).click()
}

/** Fills the login page, if it shows, with the admin's email and the given password (default: ADMIN_PASSWORD). */
export async function submitPassword(page: Page, password = adminCredentials().password) {
  await expect(loginHeading(page)).toBeVisible()
  await page.getByLabel('Email').fill(adminCredentials().email)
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
