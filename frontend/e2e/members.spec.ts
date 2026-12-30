import { expect, test } from '@playwright/test'
import { signOut } from './support/menus'
import { inviteMember, joinByInvitation } from './support/second-person'
import { adminCredentials, signIn } from './support/sign-in'

test('AC-33.22 AC-64.10 the owner sees themselves as the last owner and gets a clear message when the email cannot be sent', async ({ page }) => {
  const { email } = adminCredentials()
  const invitee = `e2e-undeliverable-${Date.now()}-${Math.floor(Math.random() * 10_000)}@example.com`

  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Members' }).click()
  await expect(page.getByRole('heading', { name: 'Members', level: 1 })).toBeVisible()

  // The only owner: marked "You" and "Last owner", with no way to remove or demote themselves.
  const own = page.getByRole('row').filter({ has: page.getByRole('cell', { name: new RegExp(`^${email}`) }) })
  await expect(own.getByText('You', { exact: true })).toBeVisible()
  await expect(own.getByText('Last owner', { exact: true })).toBeVisible()
  await expect(own.getByRole('button')).toHaveCount(0)

  // AC-33.2: the mailbox refuses the address (AC-64.2), so the server answers 502, the dialog says so, and no invitation appears.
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

test('AC-64.12 AC-33.8 an invited person joins through the email, signs out and in again, and the owner sees them', async ({ page, browser, baseURL }) => {
  test.slow() // the second sign-in may wait for the next 30-second code
  const email = `e2e-member-${Date.now()}-${Math.floor(Math.random() * 10_000)}@example.com`
  await signIn(page)
  await inviteMember(page, { email, role: 'Member' })
  await expect(page.getByRole('button', { name: `Revoke invitation for ${email}` })).toBeVisible()

  const member = await joinByInvitation(browser, baseURL, email)
  try {
    await signOut(member.page)
    await expect(member.page).toHaveURL(/\/account\/login/)
    await member.signIn()
    await expect(member.page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
    await expect(member.page.getByRole('button', { name: /^Account/ })).toContainText(email)

    await member.page.goto(member.link)
    await expect(member.page.getByRole('heading', { name: 'This invitation has already been used' })).toBeVisible()
  } finally {
    await member.close()
  }

  // The same row holds the actions of a member now, not those of an invitation.
  await page.reload()
  await expect(page.getByRole('button', { name: `Change role of ${email}` })).toBeVisible()
  await expect(page.getByRole('button', { name: `Revoke invitation for ${email}` })).toHaveCount(0)
})
