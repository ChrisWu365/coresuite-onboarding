import { expect, test } from '@playwright/test'
import { adminCredentials, signIn } from './support/sign-in'

// AC-33.22. The E2E stack sends no email, so accepting an invitation is covered by integration and component tests.
test('the owner sees themselves as the last owner and gets a clear message when email is switched off', async ({ page }) => {
  const { email } = adminCredentials()
  const invitee = `e2e-invitee-${Date.now()}-${Math.floor(Math.random() * 10_000)}@example.com`

  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Members' }).click()
  await expect(page.getByRole('heading', { name: 'Members', level: 1 })).toBeVisible()

  // The only owner: marked "You" and "Last owner", with no way to remove or demote themselves.
  const own = page.getByRole('row').filter({ has: page.getByRole('cell', { name: new RegExp(`^${email}`) }) })
  await expect(own.getByText('You', { exact: true })).toBeVisible()
  await expect(own.getByText('Last owner', { exact: true })).toBeVisible()
  await expect(own.getByRole('button')).toHaveCount(0)

  // AC-33.2: with email off the server answers 502, the dialog says so, and no invitation appears.
  await page.getByRole('button', { name: 'Invite member' }).click()
  const dialog = page.getByRole('dialog', { name: 'Invite member' })
  await dialog.getByLabel('Email').fill(invitee)
  // No role is preselected (a default by role name is not allowed), so the owner picks one, as a person would.
  await dialog.getByLabel('Role').selectOption({ label: 'Member' })
  await dialog.getByRole('button', { name: 'Send invitation' }).click()
  await expect(dialog.getByRole('alert')).toContainText('could not be sent')
  await expect(dialog).toBeVisible()
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  // AC-48.14: the form holds input, so closing it asks first.
  await page.getByRole('alertdialog', { name: 'Discard changes?' }).getByRole('button', { name: 'Discard changes' }).click()
  await expect(dialog).toBeHidden()
  await expect(page.getByText(invitee)).toHaveCount(0)
})
