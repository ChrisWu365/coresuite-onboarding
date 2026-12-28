import { expect, test } from '@playwright/test'
import { fillNewCandidate, publishContractTemplate } from './support/candidate'
import { signIn } from './support/sign-in'

// Paging itself needs more than 50 records and is covered by unit and integration tests; this journey covers what the
// server does for one list: search, whole email address, order, and what of it is in the URL.
test('AC-52.2 AC-52.5 AC-52.8 AC-52.11 HR searches the candidates, orders them and finds one by the whole email address', async ({ page }) => {
  // The database is shared and never reset: every run needs its own candidates.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const people = [
    { name: `E2E Paged Bravo ${suffix}`, email: `e2e-paged-b-${suffix}@example.com` },
    { name: `E2E Paged Alpha ${suffix}`, email: `e2e-paged-a-${suffix}@example.com` },
  ]
  await signIn(page)
  await publishContractTemplate(page)
  const nav = page.getByRole('navigation', { name: 'Main' })
  await nav.getByRole('link', { name: 'Candidates' }).click()
  for (const person of people) {
    await page.getByRole('button', { name: 'New candidate' }).click()
    const sheet = page.getByRole('dialog', { name: 'New candidate' })
    await fillNewCandidate(sheet, { ...person, role: 'Cleaner' })
    await sheet.getByRole('button', { name: 'Create candidate' }).click()
    await page.getByRole('dialog', { name: 'Candidate created' }).getByRole('button', { name: 'Done' }).click()
  }

  const rows = page.getByRole('row').filter({ has: page.getByRole('cell') })
  const search = page.getByRole('searchbox', { name: 'Search candidates' })
  // One person first: two rows may be listed before any search is sent.
  await search.fill(`E2E Paged Alpha ${suffix}`)
  await expect(rows).toHaveCount(1)
  await search.fill(suffix)
  await expect(rows).toHaveCount(2)
  // Newest first by default.
  await expect(rows.first()).toContainText(people[1].name)

  await page.getByRole('combobox', { name: 'Order' }).selectOption({ label: 'Oldest first' })
  await expect(rows.first()).toContainText(people[0].name)
  await page.getByRole('combobox', { name: 'Order' }).selectOption({ label: 'Name' })
  await expect(rows.first()).toContainText(people[1].name)
  await expect(page).toHaveURL(/\/app\/candidates\?sort=Name$/)

  await search.fill(people[0].email.toUpperCase())
  await expect(rows).toHaveCount(1)
  await expect(rows.first()).toContainText(people[0].name)
  await search.fill(people[0].email.split('@')[0])
  await expect(page.getByText('No candidates match your search.')).toBeVisible()

  // The order is in the URL, the search text is not; both come back after a reload.
  await search.fill(suffix)
  await expect(rows).toHaveCount(2)
  await page.reload()
  await expect(search).toHaveValue(suffix)
  await expect(rows.first()).toContainText(people[1].name)
  await expect(page).toHaveURL(/\/app\/candidates\?sort=Name$/)
})
