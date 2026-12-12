import path from 'node:path'
import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// `npm run e2e` runs from the frontend folder.
const fixture = (name: string) => path.join(process.cwd(), 'e2e', 'fixtures', name)

test('the admin previews and publishes a contract template, then uploads a second version', async ({ page }) => {
  // The database is shared and never reset: every run needs its own title.
  const title = `E2E Agreement ${Date.now()}-${Math.floor(Math.random() * 10_000)}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('complementary').getByRole('link', { name: 'Contracts' }).click()
  await expect(page.getByRole('heading', { name: 'Contract templates' })).toBeVisible()
  await page.getByRole('banner').getByRole('button', { name: 'Upload template' }).click()

  const sheet = page.getByRole('dialog', { name: 'Upload template' })
  await sheet.getByLabel('Title').fill(title)
  await sheet.getByLabel('Word file (.docx)').setInputFiles(fixture('contract-template.docx'))

  // The preview goes through the real converter (Gotenberg) and shows the PDF from a blob URL.
  await sheet.getByRole('button', { name: 'Preview' }).click()
  const preview = page.getByRole('dialog', { name: 'Preview' })
  await expect(preview.locator('iframe[src^="blob:"]')).toBeVisible({ timeout: 60_000 })
  await preview.getByRole('button', { name: 'Close' }).click()
  await expect(preview).toBeHidden()

  await sheet.getByRole('button', { name: 'Publish' }).click()
  await expect(sheet).toBeHidden()
  await page.getByRole('link', { name: title }).click()

  await expect(page.getByRole('heading', { name: title })).toBeVisible()
  await expect(page.getByText('Active', { exact: true })).toBeVisible()
  await expect(page.getByRole('row', { name: /v1.*Latest/ })).toBeVisible()

  await page.getByRole('banner').getByRole('button', { name: 'Upload new version' }).click()
  const versionSheet = page.getByRole('dialog', { name: 'Upload new version' })
  await versionSheet.getByLabel('Word file (.docx)').setInputFiles(fixture('contract-template-v2.docx'))
  await versionSheet.getByRole('button', { name: 'Publish' }).click()
  await expect(versionSheet).toBeHidden()

  await expect(page.getByRole('row', { name: /v2.*Latest/ })).toBeVisible()
  await expect(page.getByRole('row', { name: /v1/ }).filter({ hasText: 'Latest' })).toHaveCount(0)
})

test('the admin downloads the sample contract template from the upload dialog (AC-20.5)', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('complementary').getByRole('link', { name: 'Contracts' }).click()
  await expect(page.getByRole('heading', { name: 'Contract templates' })).toBeVisible()
  await page.getByRole('banner').getByRole('button', { name: 'Upload template' }).click()

  const sheet = page.getByRole('dialog', { name: 'Upload template' })
  const downloadStarted = page.waitForEvent('download')
  await sheet.getByRole('button', { name: 'Download sample template' }).click()

  expect((await downloadStarted).suggestedFilename()).toBe('contract-template-sample.docx')
})
