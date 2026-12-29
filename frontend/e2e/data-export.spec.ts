import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { adminCredentials, nextCode, signIn } from './support/sign-in'

// AC-51.3, AC-51.13, AC-51.22. The E2E stack has only the Owner, so "no menu entry without the permission" (AC-51.1) is covered
// by component tests.
test('AC-51.3 AC-51.13 the owner exports the company data, gets a ZIP and the list says Completed', async ({ page }) => {
  // A code counts once, so the test may wait for the next 30-second step, for the sign-in and again for the export.
  test.slow()
  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Export data' }).click()
  await expect(page.getByRole('heading', { name: 'Export data', level: 1 })).toBeVisible()

  await page.getByRole('button', { name: 'Export data' }).click()
  const dialog = page.getByRole('dialog', { name: 'Confirm that it is you' })
  await dialog.getByLabel('6-digit code').fill(await nextCode())
  const downloading = page.waitForEvent('download')
  await dialog.getByRole('button', { name: 'Start the download' }).click()

  const download = await downloading
  await expect(dialog).toBeHidden()
  expect(download.suggestedFilename()).toMatch(/^coresuite-export-\d{4}-\d{2}-\d{2}\.zip$/)
  expect(await download.failure()).toBeNull()
  const file = await readFile(await download.path())
  expect(file.subarray(0, 4).toString('latin1')).toBe('PK\u0003\u0004')

  // The newest entry is the first row under the header; the page asks again by itself until it has ended.
  const newest = page.getByRole('table').getByRole('row').nth(1)
  await expect(newest.getByText('Completed', { exact: true })).toBeVisible({ timeout: 30_000 })
  await expect(newest.getByRole('cell', { name: adminCredentials().email, exact: true })).toBeVisible()
  await expect(page.getByText('The whole file was sent')).toBeVisible()
})
