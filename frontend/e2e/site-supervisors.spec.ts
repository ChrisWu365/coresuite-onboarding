import { randomUUID } from 'node:crypto'
import { expect, test } from '@playwright/test'
import { adminCredentials, signIn } from './support/sign-in'

// AC-55.26, the owner's half. The E2E stack sends no email, so no second account can exist (the invitation is refused with
// 502, as in members.spec.ts): what the limited member then sees is covered by integration and component tests.
test('AC-55.26 AC-55.2 the owner can invite a member limited to a site, and a guessed address is not found', async ({ page }) => {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const site = `E2E Limit Site ${suffix}`
  const { email } = adminCredentials()

  await signIn(page)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await menu.getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(site)
  await sheet.getByLabel('Address').fill('1 Queen Street, Auckland')
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()

  // AC-55.3 / 55.4: the Owner sees everyone and nobody limits themselves.
  await menu.getByRole('link', { name: 'Members' }).click()
  const own = page.getByRole('row').filter({ has: page.getByRole('cell', { name: new RegExp(`^${email}`) }) })
  await expect(own.getByRole('cell', { name: 'All sites', exact: true })).toBeVisible()
  await expect(own.getByRole('button')).toHaveCount(0)

  await page.getByRole('button', { name: 'Invite member' }).click()
  const dialog = page.getByRole('dialog', { name: 'Invite member' })
  await dialog.getByLabel('Email').fill(`e2e-supervisor-${suffix}@example.com`)
  await dialog.getByLabel('Role').selectOption({ label: 'Member' })
  await dialog.getByRole('radio', { name: 'Only people at these sites' }).check()
  await expect(dialog.getByText('This member will see nobody until you choose a site.')).toBeVisible()
  await dialog.getByRole('checkbox', { name: site, exact: true }).check()
  await expect(dialog.getByText('This member will see nobody until you choose a site.')).toHaveCount(0)
  await expect(dialog.getByText('With a limit, the role Member can only')).toBeVisible()
  await dialog.getByRole('button', { name: 'Send invitation' }).click()
  // The server accepts the limit and only then fails to send the email.
  await expect(dialog.getByRole('alert')).toContainText('could not be sent')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await page.getByRole('alertdialog', { name: 'Discard changes?' }).getByRole('button', { name: 'Discard changes' }).click()
  await expect(dialog).toBeHidden()

  await page.goto(`/app/employees/${randomUUID()}`)
  await expect(page.getByText('Employee not found', { exact: true })).toBeVisible()
})
