import { expect, test } from '@playwright/test'
import { signIn } from './support/sign-in'

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

// AC-48.22 (third journey), with AC-48.14, 48.15, 48.17. Nothing is saved.
test('AC-48.22 HR is asked before losing a half-filled form', async ({ page }) => {
  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill('E2E half filled')
  const question = page.getByRole('alertdialog', { name: 'Discard changes?' })

  await page.keyboard.press('Escape')
  await expect(question.getByRole('button', { name: 'Keep editing' })).toBeFocused()
  await question.getByRole('button', { name: 'Keep editing' }).click()
  await expect(sheet.getByLabel('Name')).toHaveValue('E2E half filled')

  await sheet.getByRole('button', { name: 'Cancel' }).click()
  await question.getByRole('button', { name: 'Discard changes' }).click()
  await expect(sheet).toBeHidden()

  // A chosen file is a change; removing it makes the form unchanged again, so it closes at once.
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  const upload = page.getByRole('dialog', { name: 'Upload H&S document' })
  await upload.getByLabel('File (PDF or Word)').setInputFiles({ name: 'safety.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await upload.getByRole('button', { name: 'Cancel' }).click()
  await question.getByRole('button', { name: 'Keep editing' }).click()
  await expect(upload.getByText('safety.pdf', { exact: true })).toBeVisible()
  await upload.getByRole('button', { name: 'Remove', exact: true }).click()
  await upload.getByRole('button', { name: 'Cancel' }).click()
  await expect(upload).toBeHidden()
  await expect(question).toHaveCount(0)
})

test('AC-48.22 HR is asked before losing an edited email template', async ({ page }) => {
  await signIn(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Email templates' }).click()
  await page.getByRole('link', { name: 'Employee onboarding invitation' }).click()
  const subject = page.getByLabel('Subject')
  await subject.fill('E2E unsaved subject')
  const editor = page.url()
  const question = page.getByRole('alertdialog', { name: 'Discard changes?' })
  const sites = page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Sites' })

  await sites.click()
  await question.getByRole('button', { name: 'Keep editing' }).click()
  await expect(page).toHaveURL(editor)
  await expect(subject).toHaveValue('E2E unsaved subject')

  await page.goBack()
  await question.getByRole('button', { name: 'Keep editing' }).click()
  await expect(page).toHaveURL(editor)
  await expect(subject).toHaveValue('E2E unsaved subject')

  await sites.click()
  await question.getByRole('button', { name: 'Discard changes' }).click()
  await expect(page.getByRole('heading', { name: 'Sites', level: 1 })).toBeVisible()
})
