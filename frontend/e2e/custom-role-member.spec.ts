import { expect, test } from '@playwright/test'
import { inviteMember, joinByInvitation } from './support/second-person'
import { signIn } from './support/sign-in'

// AC-64.14, with AC-35.15, AC-51.1 and AC-55.25: what a member with a custom role has, lacks, and loses while signed in.
test('AC-64.14 a member with a custom role lacks what the role lacks, and loses a right without signing in again', async ({ page, browser, baseURL }) => {
  test.slow() // an invitation and a whole joining come first
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const role = `E2E viewer ${suffix}`
  const email = `e2e-viewer-${suffix}@example.com`

  await signIn(page)
  const roles = page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Roles' })
  await roles.click()
  await page.getByRole('button', { name: 'New role' }).click()
  const create = page.getByRole('dialog', { name: 'New role' })
  await create.getByLabel('Name').fill(role)
  await create.getByRole('checkbox', { name: 'See employees' }).check()
  await create.getByRole('checkbox', { name: 'See sites' }).check()
  await create.getByRole('button', { name: 'Create role' }).click()
  await expect(create).toBeHidden()
  await inviteMember(page, { email, role })

  const viewer = await joinByInvitation(browser, baseURL, email)
  try {
    const menu = viewer.page.getByRole('navigation', { name: 'Main' }).getByRole('link')
    await expect(menu).toHaveText(['Dashboard', 'Employees', 'Sites'])
    await menu.filter({ hasText: 'Employees' }).click()
    await expect(viewer.page.getByRole('heading', { name: 'Employees', level: 1 })).toBeVisible()
    await expect(viewer.page.getByRole('link', { name: 'Import employees' })).toHaveCount(0)

    await roles.click()
    await page.getByRole('button', { name: `Edit ${role}` }).click()
    const edit = page.getByRole('dialog', { name: 'Edit role' })
    await edit.getByRole('checkbox', { name: 'See sites' }).uncheck()
    await edit.getByRole('button', { name: 'Save changes' }).click()
    await expect(edit).toBeHidden()

    // The next request says that the access changed; the menu follows by itself, at most 5 seconds later.
    await menu.filter({ hasText: 'Dashboard' }).click()
    await expect(menu).toHaveText(['Dashboard', 'Employees'], { timeout: 15_000 })

    for (const area of ['sites', 'candidates', 'export']) {
      await viewer.page.goto(`/app/${area}`)
      await expect(viewer.page.getByRole('heading', { name: 'You do not have access to this page.' })).toBeVisible()
    }
  } finally {
    await viewer.close()
  }
})
