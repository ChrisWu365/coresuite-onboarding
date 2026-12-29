import { expect, type Page } from '@playwright/test'
import { nextCode } from './sign-in'

/** On the platform's companies page: creates a company and stays on its page. Returns its id. */
export async function createCompany(page: Page, name: string) {
  await page.getByRole('button', { name: 'New company' }).click()
  const sheet = page.getByRole('dialog', { name: 'New company' })
  await sheet.getByLabel('Name').fill(name)
  await sheet.getByRole('button', { name: 'Create company' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()
  return new URL(page.url()).pathname.split('/').pop()!
}

/** On the page of a company: opens the dialog that asks for its deletion. */
export async function openDeleteDialog(page: Page, name: string) {
  await page.getByRole('button', { name: 'Delete company' }).click()
  const dialog = page.getByRole('dialog', { name: `Delete ${name}?` })
  await dialog.getByLabel('Reason').selectOption({ label: 'Made by mistake or for a test' })
  return {
    dialog,
    typedName: dialog.getByLabel(`Type the company name to confirm: ${name}`),
    code: dialog.getByLabel('6-digit code of your authenticator app'),
    confirm: dialog.getByRole('button', { name: 'Close and delete in 90 days' }),
  }
}

/** On the page of a company: closes it for its deletion in 90 days. */
export async function askForDeletion(page: Page, name: string) {
  const { dialog, typedName, code, confirm } = await openDeleteDialog(page, name)
  await typedName.fill(name)
  await code.fill(await nextCode())
  await expect(confirm).toBeEnabled()
  await confirm.click()
  await expect(dialog).toBeHidden()
  await expect(page.getByText(/^This company is deleted on /)).toBeVisible()
}

export const openCompanies = (page: Page) => page.getByRole('navigation', { name: 'Platform' }).getByRole('link', { name: 'Companies' }).click()
