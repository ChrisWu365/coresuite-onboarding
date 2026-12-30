import { expect, test, type Browser, type Page } from '@playwright/test'
import { fillNewCandidate, publishContractTemplate } from './support/candidate'
import { showAllHistory } from './support/history'
import { emailsTo, linkIn, waitForEmail } from './support/mailbox'
import { onboardWorker } from './support/onboard-worker'
import { signIn } from './support/sign-in'

// AC-46.33

/** The candidate is a different person with no session: always a brand-new browser context. */
async function openLink(browser: Browser, baseURL: string | undefined, path: string): Promise<Page> {
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  const page = await context.newPage()
  await page.goto(path)
  return page
}

/** From the candidates list: fills "New candidate" and returns the path of the issued link. */
async function invite(page: Page, name: string, email: string) {
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const sheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(sheet, { name, email, role: 'Cleaner' })
  await expect(sheet.getByLabel('Send the link by email')).toBeChecked() // AC-46.25
  await sheet.getByRole('button', { name: 'Create candidate' }).click()
  const created = page.getByRole('dialog', { name: 'Candidate created' })
  const path = new URL(await created.getByLabel('Submission link').inputValue()).pathname
  await created.getByRole('button', { name: 'Done' }).click()
  return path
}

async function openCandidate(page: Page, name: string) {
  // A closed record and its successor share the name: the newest is first in the list.
  await page.getByRole('link', { name }).first().click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
}

const suffix = () => `${Date.now()}-${Math.floor(Math.random() * 10_000)}`

test('HR closes an invited candidate and invites the same email again', async ({ page, browser, baseURL }) => {
  const id = suffix()
  const name = `E2E Closed ${id}`
  const email = `e2e-closed-${id}@example.com`
  await signIn(page)
  await publishContractTemplate(page)
  const link = await invite(page, name, email)

  await openCandidate(page, name)
  await page.getByRole('button', { name: 'Close candidate' }).click()
  const dialog = page.getByRole('dialog', { name: 'Close candidate' })
  await dialog.getByRole('button', { name: 'Close candidate' }).click()
  await expect(dialog.getByText('Reason is required.')).toBeVisible()
  await dialog.getByLabel('Reason').fill('Took another job.')
  await dialog.getByRole('button', { name: 'Close candidate' }).click()
  await expect(dialog).toBeHidden()
  await expect(page.locator('h1 + span')).toHaveText('Closed')
  await expect(page.getByRole('status').filter({ hasText: 'Reason: Took another job.' })).toBeVisible()
  await expect(page.getByRole('button', { name: /Close candidate|Correct details|Regenerate link/ })).toHaveCount(0)

  const visitor = await openLink(browser, baseURL, link)
  try {
    await expect(visitor.getByRole('heading', { name: 'This application is closed' })).toBeVisible()
    await expect(visitor.getByText('Took another job.')).toBeHidden()
  } finally {
    await visitor.context().close()
  }

  const second = await invite(page, name, email)
  expect(second).not.toBe(link)
})

test('AC-64.11 HR corrects a mistyped email: the old link stops working and the new one opens', async ({ page, browser, baseURL }) => {
  test.slow() // much happens before the wait for the email
  const id = suffix()
  const name = `E2E Corrected ${id}`
  await signIn(page)
  await publishContractTemplate(page)
  const typo = `e2e-typo-${id}@example.com`
  const fixed = `e2e-fixed-${id}@example.com`
  const oldLink = await invite(page, name, typo)

  await openCandidate(page, name)
  await page.getByRole('button', { name: 'Correct details' }).click()
  const sheet = page.getByRole('dialog', { name: 'Correct details' })
  await sheet.getByLabel('Email', { exact: true }).fill(fixed)
  await expect(sheet.getByText('The old link stops working')).toBeVisible()
  await sheet.getByRole('button', { name: 'Save changes' }).click()

  const result = page.getByRole('dialog', { name: 'Details corrected' })
  await expect(result.getByRole('status')).toContainText(`The link was sent to ${fixed}.`)
  // AC-64.11: the corrected address gets the new link, the mistyped one only ever had the first.
  const newLink = linkIn(await waitForEmail(fixed, 'Please complete your candidate details'))
  expect(newLink).toBe(new URL(await result.getByLabel('Submission link').inputValue()).pathname)
  expect((await emailsTo(typo)).map((email) => linkIn(email))).toEqual([oldLink])
  expect(newLink).not.toBe(oldLink)
  await result.getByRole('button', { name: 'Done' }).click()
  await showAllHistory(page)
  await expect(page.getByRole('list', { name: 'History' }).getByText('Details corrected')).toBeVisible()

  const oldVisitor = await openLink(browser, baseURL, oldLink)
  try {
    await expect(oldVisitor.getByRole('heading', { name: 'This link is not valid' })).toBeVisible()
  } finally {
    await oldVisitor.context().close()
  }
  const visitor = await openLink(browser, baseURL, newLink)
  try {
    await expect(visitor.getByRole('heading', { name: 'Complete your details' })).toBeVisible()
  } finally {
    await visitor.context().close()
  }
})

test('HR starts an offboarding, changes the last day and cancels it', async ({ page, request }) => {
  test.slow() // a whole onboarding comes first
  const id = suffix()
  const day = (ahead: number) => new Date(Date.now() + ahead * 86_400_000).toISOString().slice(0, 10)
  await signIn(page)
  await onboardWorker(page, request, { name: `E2E Stays ${id}`, email: `e2e-stays-${id}@example.com`, role: 'Cleaner' })

  await page.getByRole('button', { name: 'Start offboarding' }).click()
  const start = page.getByRole('dialog', { name: 'Start offboarding' })
  await start.getByLabel('Last day').fill(day(7))
  await start.getByRole('button', { name: 'Start offboarding' }).click()
  await expect(page.locator('h1 + span')).toHaveText('Offboarding in progress')

  await page.getByRole('button', { name: 'Change last day' }).click()
  const change = page.getByRole('dialog', { name: 'Change last day' })
  await change.getByLabel('Last day').fill(day(14))
  await change.getByRole('button', { name: 'Save' }).click()
  await expect(change).toBeHidden()

  await page.getByRole('button', { name: 'Cancel offboarding' }).click()
  const cancel = page.getByRole('dialog', { name: 'Cancel offboarding' })
  await expect(cancel.getByText(/H&S documents assigned to others/)).toBeVisible()
  await cancel.getByRole('button', { name: 'Cancel offboarding' }).click()
  await expect(cancel).toBeHidden()
  await expect(page.locator('h1 + span')).toHaveText('Active')
  await showAllHistory(page)
  const history = page.getByRole('list', { name: 'History' })
  await expect(history.getByText('Last day changed')).toBeVisible()
  await expect(history.getByText('Offboarding cancelled')).toBeVisible()
})
