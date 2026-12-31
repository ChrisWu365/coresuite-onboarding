import { expect, test } from '@playwright/test'
import { emailsTo, waitForEmail } from './support/mailbox'
import { adminCredentials, signIn } from './support/sign-in'

test('the admin edits, previews, saves and resets an email template', async ({ page }) => {
  await signIn(page)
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

  // The draft on the screen goes to the admin's own address. A failed test email is covered by integration and component tests.
  const { email } = adminCredentials()
  const before = (await emailsTo(email)).length
  await page.getByRole('button', { name: 'Send me a test email' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Send test email' }).click()
  await expect(page.getByText(`Test email sent to ${email}.`)).toBeVisible()
  await expect(page.getByRole('dialog')).toBeHidden()
  const sent = await waitForEmail(email, /E2E subject for /, { after: before })
  expect(sent.text).toContain('E2E marker')

  await reset()
  await expect(body).toHaveValue(predefinedBody)
  await expect(page.getByText('Predefined wording', { exact: true })).toBeVisible()
})
