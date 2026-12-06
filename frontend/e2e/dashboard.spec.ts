import { expect, test } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

const submission = {
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street, Auckland',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
}

test('the dashboard shows the review queue, onboarding, site headcount and recent activity', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Dashboard Worker ${suffix}`
  const siteName = `E2E Dashboard Site ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  const reviewQueue = page.getByRole('region', { name: 'Review queue' })
  const onboarding = page.getByRole('region', { name: 'Onboarding' })
  const headcount = page.getByRole('region', { name: 'Site headcount' })
  const activity = page.getByRole('region', { name: 'Recent activity' })
  for (const panel of [reviewQueue, onboarding, headcount, activity]) {
    await expect(panel).toBeVisible()
    await expect(panel.getByText('Loading…')).toBeHidden()
  }

  // A new site: shown in the headcount with 0.
  await page.getByRole('navigation').getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New site' }).click()
  const siteSheet = page.getByRole('dialog', { name: 'New site' })
  await siteSheet.getByLabel('Name').fill(siteName)
  await siteSheet.getByRole('button', { name: 'Create site' }).click()
  await expect(siteSheet).toBeHidden()

  // A candidate who submitted their details waits in the review queue.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(candidateName)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-dashboard-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Cleaner')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)

  await page.getByRole('navigation').getByRole('link', { name: 'Dashboard' }).click()
  await expect(reviewQueue.getByRole('link', { name: candidateName })).toBeVisible()
  await expect(headcount.getByRole('listitem').filter({ hasText: siteName })).toContainText('0')

  // Following the link, the candidate is approved and converted: it leaves the queue and starts onboarding.
  await reviewQueue.getByRole('link', { name: candidateName }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('link', { name: 'View employee' }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()

  await page.getByRole('navigation').getByRole('link', { name: 'Dashboard' }).click()
  await expect(reviewQueue.getByRole('link', { name: candidateName })).toBeHidden()
  const employee = onboarding.getByRole('listitem').filter({ hasText: candidateName })
  await expect(employee).toContainText('Contract: None')
  await expect(employee).toContainText(/H&S: \d+ Pending/)
  await expect(employee).toContainText('Sites: 0')
  await expect(employee).not.toContainText('Ready to activate')
  await expect(activity.getByRole('listitem').first()).toContainText('ConvertedToEmployee')
})
