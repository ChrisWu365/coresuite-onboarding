import { expect, test, type Page } from '@playwright/test'
import { importPeople } from './support/import-people'
import { joinByInvitation } from './support/second-person'
import { adminCredentials, signIn } from './support/sign-in'

/** Types into the search box and returns its options once the answer to the whole text is there. */
async function searchFor(page: Page, text: string) {
  await page.getByRole('complementary').getByRole('button', { name: 'Search' }).click()
  const box = page.getByRole('dialog', { name: 'Search' })
  await box.getByRole('combobox').fill(text)
  await expect(box.getByRole('listbox')).toHaveAttribute('aria-busy', 'false')
  return box.getByRole('option')
}

test('AC-55.26 AC-55.2 AC-64.13 a member limited to one site sees only its person, in the list, on the dashboard and in the search', async ({ page, browser, baseURL }) => {
  test.slow() // two people, an invitation and a whole joining come first
  const prefix = `E2E Limit ${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const [mine, theirs] = [`${prefix} Mine`, `${prefix} Theirs`]
  const [site, otherSite] = [`${prefix} Yard`, `${prefix} Depot`]
  const address = (who: string) => `${prefix.toLowerCase().replaceAll(' ', '-')}-${who}@example.com`
  const { email } = adminCredentials()

  await signIn(page)
  await importPeople(page, [
    { name: mine, email: address('mine'), site },
    { name: theirs, email: address('theirs'), site: otherSite },
  ])
  const menu = page.getByRole('navigation', { name: 'Main' })
  await menu.getByRole('link', { name: 'Employees' }).click()
  await page.getByRole('searchbox', { name: 'Search employees' }).fill(theirs)
  await page.getByRole('link', { name: theirs, exact: true }).click()
  await expect(page.getByRole('heading', { name: theirs, level: 1 })).toBeVisible()
  const theirPage = new URL(page.url()).pathname
  // The text finds all four for the Owner, so what the limited member does not find below is withheld, not misspelt.
  await expect(await searchFor(page, prefix)).toHaveCount(4)
  await page.keyboard.press('Escape')

  // AC-55.3 / 55.4: the Owner sees everyone and nobody limits themselves.
  await menu.getByRole('link', { name: 'Members' }).click()
  const own = page.getByRole('row').filter({ has: page.getByRole('cell', { name: new RegExp(`^${email}`) }) })
  await expect(own.getByRole('cell', { name: 'All sites', exact: true })).toBeVisible()
  await expect(own.getByRole('button')).toHaveCount(0)

  await page.getByRole('button', { name: 'Invite member' }).click()
  const dialog = page.getByRole('dialog', { name: 'Invite member' })
  await dialog.getByLabel('Email').fill(address('supervisor'))
  await dialog.getByLabel('Role').selectOption({ label: 'Member' })
  await dialog.getByRole('radio', { name: 'Only people at these sites' }).check()
  await expect(dialog.getByText('This member will see nobody until you choose a site.')).toBeVisible()
  await dialog.getByRole('checkbox', { name: site, exact: true }).check()
  await expect(dialog.getByText('This member will see nobody until you choose a site.')).toHaveCount(0)
  await expect(dialog.getByText('With a limit, the role Member can only')).toBeVisible()
  await dialog.getByRole('button', { name: 'Send invitation' }).click()
  await expect(dialog).toBeHidden()
  const invited = page.getByRole('row').filter({ has: page.getByRole('cell', { name: address('supervisor'), exact: true }) })
  await expect(invited).toContainText(site)

  const supervisor = await joinByInvitation(browser, baseURL, address('supervisor'))
  try {
    const view = supervisor.page
    // The dashboard counts and names only what is theirs.
    await expect(view.getByRole('status', { name: 'You see the people at your sites' })).toContainText(site)
    await expect(view.getByRole('region', { name: 'Workforce' }).getByRole('link', { name: /^Active\s*1\s*Across 1 site$/ })).toBeVisible()
    const sites = view.getByRole('region', { name: 'Your sites' }).getByRole('listitem')
    await expect(sites).toHaveCount(1)
    await expect(sites).toContainText(site)

    const items = view.getByRole('navigation', { name: 'Main' }).getByRole('link')
    await expect(items.filter({ hasText: 'Employees' })).toHaveCount(1)
    await expect(items.filter({ hasText: /Candidates|Members|Email log|Export data/ })).toHaveCount(0)

    // The search: the person and the site, nothing of the other site.
    const found = await searchFor(view, prefix)
    await expect(found).toHaveCount(2)
    await expect(found.filter({ hasText: mine })).toHaveCount(1)
    await expect(found.filter({ hasText: site })).toHaveCount(1)
    await view.keyboard.press('Escape')

    // The list without any filter: the heading row and one person.
    await items.filter({ hasText: 'Employees' }).click()
    await expect(view.getByRole('link', { name: mine, exact: true })).toBeVisible()
    await expect(view.getByRole('table').getByRole('row')).toHaveCount(2)

    // The address of somebody who exists, at the other site.
    await view.goto(theirPage)
    await expect(view.getByText('Employee not found', { exact: true })).toBeVisible()
    await expect(view.getByText(theirs)).toHaveCount(0)
  } finally {
    await supervisor.close()
  }
})
