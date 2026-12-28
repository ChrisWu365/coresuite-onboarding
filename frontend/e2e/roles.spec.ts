import { expect, test } from '@playwright/test'
import { signIn } from './support/sign-in'

// AC-35.15. The E2E stack sends no email and has only the Owner, so partial access is covered by component and integration tests.
test('AC-35.15 the owner creates a role, edits its permissions, is offered it when inviting, and deletes it', async ({ page }) => {
  const name = `E2E role ${Date.now()}`
  const menu = page.getByRole('navigation', { name: 'Main' })

  await signIn(page)
  await menu.getByRole('link', { name: 'Roles' }).click()
  await expect(page.getByRole('heading', { name: 'Roles', level: 1 })).toBeVisible()

  await page.getByRole('button', { name: 'New role' }).click()
  const create = page.getByRole('dialog', { name: 'New role' })
  await create.getByLabel('Name').fill(name)
  await create.getByRole('checkbox', { name: 'Manage H&S documents' }).check()
  // AC-35.16: the chain is ticked and locked.
  await expect(create.getByRole('checkbox', { name: 'See employees' })).toBeChecked()
  await expect(create.getByRole('checkbox', { name: 'See employees' })).toBeDisabled()
  await create.getByRole('button', { name: 'Create role' }).click()
  await expect(create).toBeHidden()
  const row = page.getByRole('row').filter({ has: page.getByRole('cell', { name, exact: true }) })
  await expect(row).toContainText('3 of')

  await row.getByRole('button', { name: `Edit ${name}` }).click()
  const edit = page.getByRole('dialog', { name: 'Edit role' })
  await edit.getByRole('checkbox', { name: 'See sites' }).check()
  await edit.getByRole('button', { name: 'Save changes' }).click()
  await expect(edit).toBeHidden()
  await expect(row).toContainText('4 of')

  await menu.getByRole('link', { name: 'Members' }).click()
  await page.getByRole('button', { name: 'Invite member' }).click()
  const invite = page.getByRole('dialog', { name: 'Invite member' })
  // Selecting fails unless the role is offered. Nothing is sent, so no invitation keeps the role in use.
  await invite.getByLabel('Role').selectOption({ label: name })
  await invite.getByRole('button', { name: 'Cancel' }).click()
  await page.getByRole('alertdialog', { name: 'Discard changes?' }).getByRole('button', { name: 'Discard changes' }).click()
  await expect(invite).toBeHidden()

  await menu.getByRole('link', { name: 'Roles' }).click()
  await row.getByRole('button', { name: `Delete ${name}` }).click()
  const remove = page.getByRole('dialog', { name: 'Delete role' })
  await remove.getByRole('button', { name: 'Delete role' }).click()
  await expect(remove).toBeHidden()
  await expect(row).toHaveCount(0)
})
