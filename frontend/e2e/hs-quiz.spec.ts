import path from 'node:path'
import { expect, test } from '@playwright/test'
import { fillQuiz } from './support/hs-quiz'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// `npm run e2e` runs from the frontend folder.
const fixture = (name: string) => path.join(process.cwd(), 'e2e', 'fixtures', name)

// Needs the Gotenberg converter of the E2E stack: the Word file is converted to the PDF that is stored.
test('AC-15.11 / AC-24.6 the admin uploads a Word H&S document with a quiz in the sheet, the detail shows the Word source and the quiz, and a new version starts from a copy of it', async ({ page }) => {
  // The database is shared and never reset: every run needs its own title.
  const title = `E2E Quiz ${Date.now()}-${Math.floor(Math.random() * 10_000)}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()

  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'H&S documents' }).click()
  await page.getByRole('button', { name: 'Upload H&S document' }).click()
  // The upload is a sheet (AC-24.6); it is still a dialog to assistive technology.
  const dialog = page.getByRole('dialog', { name: 'Upload H&S document' })
  await dialog.getByLabel('Title').fill(title)
  await dialog.getByLabel('File (PDF or Word)').setInputFiles(fixture('contract-template.docx'))

  // Mandatory (the default) without a quiz is refused before anything is sent.
  await dialog.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(dialog.getByText('Question 1: the text must be 1 to 500 characters.')).toBeVisible()

  await fillQuiz(dialog)
  await dialog.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(dialog).toBeHidden()

  await page.getByRole('link', { name: title }).click()
  const history = page.getByRole('region', { name: 'Version history' })
  await expect(history.getByText('Word', { exact: true })).toBeVisible()
  await expect(history.getByText('3 questions')).toBeVisible()
  // AC-24.5: the quiz card shows the current version's questions.
  const quiz = page.getByRole('region', { name: 'Quiz', exact: true })
  await expect(quiz.getByText('1. Where is exit 1?')).toBeVisible()
  await expect(quiz.getByText('Left 1')).toBeVisible()
  await expect(quiz.getByText('Right 3')).toBeVisible()
  // The stored file is the converted PDF.
  await expect(history.getByText(/\.pdf$/)).toBeVisible()

  // AC-24.6: publishing starts the quiz as a copy of the current version's.
  await page.getByRole('button', { name: 'Publish new version' }).click()
  const publish = page.getByRole('dialog', { name: 'Publish new version' })
  await expect(publish.getByText('The quiz starts as a copy of version 1.')).toBeVisible()
  await expect(publish.getByLabel('Question 1 text')).toHaveValue('Where is exit 1?')
  await publish.getByLabel('File (PDF or Word)').setInputFiles(fixture('contract-template.docx'))
  await publish.getByRole('button', { name: 'Publish', exact: true }).click()
  await expect(publish).toBeHidden()
  await expect(history.getByRole('row', { name: /v2.*Latest/ })).toBeVisible()
})
