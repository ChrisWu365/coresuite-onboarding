import { expect, test, type Page } from '@playwright/test'
import { askForDeletion, createCompany, openCompanies } from './support/companies'
import { linkIn, waitForEmail } from './support/mailbox'
import { openPlatformAdmin, workspaceMenu } from './support/menus'
import { joinByInvitation } from './support/second-person'
import { signIn } from './support/sign-in'

/** On the page of a company without an owner: invites the first one. */
async function inviteFirstOwner(page: Page, email: string) {
  await page.getByLabel('Owner email').fill(email)
  await page.getByRole('button', { name: 'Send invitation' }).click()
  await expect(page.getByText('Invitation sent', { exact: true })).toBeVisible()
}

// AC-64.15, with AC-34.8, AC-60.5, AC-60.6, AC-60.7, AC-60.9 and, for an account that exists, AC-33.9.
test('AC-64.15 the first owner joins by email, sees the company leave and come back, and joins a second one', async ({ page, browser, baseURL }) => {
  test.setTimeout(150_000) // the administrator's code may wait for the next 30-second step
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const [first, second] = [`E2E Owned ${suffix}`, `E2E Second ${suffix}`]
  const email = `e2e-owner-${suffix}@example.com`

  await signIn(page)
  await openPlatformAdmin(page)
  await createCompany(page, first)
  await inviteFirstOwner(page, email)

  const owner = await joinByInvitation(browser, baseURL, email)
  try {
    const view = owner.page
    await expect(view.getByRole('complementary').getByText(first, { exact: true })).toBeVisible()

    // The company has an owner now, so the administrator's page is read again before the deletion is asked for.
    await page.reload()
    await expect(page.getByText('This company has an owner.', { exact: false })).toBeVisible()
    await askForDeletion(page, first)
    const told = await waitForEmail(email, `${first} and its data will be deleted`)
    expect(told.text).not.toMatch(/https?:/)

    await view.reload()
    await expect(view.getByRole('heading', { name: `${first} is leaving CoreSuite`, level: 1 })).toBeVisible()
    await expect(view.getByText(/^All data is deleted on /)).toBeVisible()
    await expect(view.getByRole('button', { name: 'Export data' })).toBeEnabled()
    await expect(view.getByRole('navigation', { name: 'Main' })).toHaveCount(0)

    await page.getByRole('button', { name: 'Cancel the deletion' }).click()
    await page.getByRole('dialog', { name: 'Cancel the deletion?' }).getByRole('button', { name: 'Cancel the deletion' }).click()
    await expect(page.getByText('The deletion is cancelled')).toBeVisible()
    await waitForEmail(email, `${first} will not be deleted`)
    await view.getByRole('button', { name: 'Check again' }).click()
    await expect(view.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

    // AC-33.9: the same person has an account now, so the next invitation only asks them to accept.
    await openCompanies(page)
    await createCompany(page, second)
    await inviteFirstOwner(page, email)
    await view.goto(linkIn(await waitForEmail(email, `You are invited to join ${second} on CoreSuite`)))
    await expect(view.getByRole('heading', { name: `Join ${second} as Owner` })).toBeVisible()
    await view.getByRole('button', { name: 'Accept invitation' }).click()
    await expect(view.getByRole('heading', { name: `You joined ${second}` })).toBeVisible()
    await view.getByRole('link', { name: 'Open CoreSuite' }).click()
    await expect(view.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
    await workspaceMenu(view).click()
    await expect(view.getByRole('menuitemradio', { name: second })).toBeChecked()
    await expect(view.getByRole('menuitemradio', { name: first })).not.toBeChecked()
  } finally {
    await owner.close()
  }
})
