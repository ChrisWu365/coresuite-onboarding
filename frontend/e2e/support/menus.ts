import { expect, type Page } from '@playwright/test'

// The two menus of the signed-in shells: the workspace menu at the top left and the account menu at the bottom.
export const workspaceMenu = (page: Page) => page.getByRole('button', { name: /^Workspace: / })

/** From the company workspace to the platform console, through the workspace menu. */
export async function openPlatformAdmin(page: Page) {
  await workspaceMenu(page).click()
  await page.getByRole('menuitemradio', { name: 'Platform Admin' }).click()
  await expect(page.getByRole('heading', { name: 'Companies', level: 1 })).toBeVisible()
}

export async function signOut(page: Page) {
  await page.getByRole('button', { name: /^Account/ }).click()
  await page.getByRole('menuitem', { name: 'Sign out' }).click()
}
