import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

test('the admin edits, previews, saves and resets an email template', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('complementary').getByRole('link', { name: 'Email templates' }).click()
  await expect(page.getByRole('heading', { name: 'Email templates' })).toBeVisible()
  await page.getByRole('link', { name: 'Employee onboarding invitation' }).click()

  // Start from the predefined wording so reruns are stable: reset first, whatever an earlier run left.
  const reset = async () => {
    await page.getByRole('button', { name: 'Reset to predefined' }).click()
    await page.getByRole('dialog').getByRole('button', { name: 'Reset', exact: true }).click()
    await expect(page.getByText('Template reset to the predefined wording.')).toBeVisible()
  }

  await reset()
  const subject = page.getByLabel('Subject')
  const body = page.getByLabel('Body')
  const predefinedBody = await body.inputValue()

  await subject.fill('E2E subject for {{Name}}')
  await body.fill(`${predefinedBody}\n\nE2E marker`)

  // AC-24.12: the preview card asks for a click until the admin previews.
  const preview = page.getByRole('region', { name: 'Preview' })
  await expect(preview.getByText('Click Preview to see how this email reads with sample data.')).toBeVisible()
  await page.getByRole('button', { name: 'Preview' }).click()
  await expect(preview.getByText('E2E marker')).toBeVisible()
  await expect(preview.getByText(/^E2E subject for /)).toBeVisible()

  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Template saved.')).toBeVisible()
  await expect(page.getByText(/^Edited .* by /)).toBeVisible()

  // Email is off on the E2E stack, so the test email can only fail with the server's message.
  await page.getByRole('button', { name: 'Send me a test email' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Send test email' }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toHaveText('The test email could not be sent.')
  await page.getByRole('dialog').getByRole('button', { name: 'Cancel' }).click()

  await reset()
  await expect(body).toHaveValue(predefinedBody)
  await expect(page.getByText('Predefined wording', { exact: true })).toBeVisible()
})
