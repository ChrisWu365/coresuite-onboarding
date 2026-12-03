import { expect, test, type Page } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

// The smallest body the server accepts as a PDF: it only checks the "%PDF-" signature.
const pdfBytes = Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n')

const submission = {
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street, Auckland',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
}

async function createSite(page: Page, name: string) {
  await page.getByRole('navigation').getByRole('link', { name: 'Sites' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New site' }).click()
  const sheet = page.getByRole('dialog', { name: 'New site' })
  await sheet.getByLabel('Name').fill(name)
  await sheet.getByRole('button', { name: 'Create site' }).click()
  await expect(sheet).toBeHidden()
  await expect(page.getByRole('link', { name, exact: true })).toBeVisible()
}

// Assigns the open employee to `site` from the employee page.
async function assign(page: Page, site: string, role: string) {
  await page.getByRole('button', { name: 'Assign to a site' }).click()
  const dialog = page.getByRole('dialog', { name: 'Assign to a site' })
  await dialog.getByLabel('Site', { exact: true }).selectOption({ label: site })
  await dialog.getByLabel('Role at site (optional)').fill(role)
  await dialog.getByLabel('Start date').fill('2026-01-05')
  await dialog.getByRole('button', { name: 'Assign', exact: true }).click()
  await expect(dialog).toBeHidden()
  await expect(page.getByRole('row', { name: new RegExp(site) })).toBeVisible()
}

test('the admin assigns an employee to two sites, ends one and sees both site pages', async ({ page, request }) => {
  // The database is shared and never reset: every run needs its own names.
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 10_000)}`
  const candidateName = `E2E Worker ${suffix}`
  const siteA = `E2E Site A ${suffix}`
  const siteB = `E2E Site B ${suffix}`

  await page.goto('/')
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/sites$/)

  await createSite(page, siteA)
  await createSite(page, siteB)

  // A candidate becomes an employee: the candidate submits through the public API, the admin reviews and converts.
  await page.getByRole('navigation').getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('banner').getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await createSheet.getByLabel('Full name').fill(candidateName)
  await createSheet.getByLabel('Email', { exact: true }).fill(`e2e-${suffix}@example.com`)
  await createSheet.getByLabel('Position title').fill('Site Supervisor')
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await page.getByRole('link', { name: candidateName }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  expect((await request.post(`/api/public/candidates/${token}/submit`, { data: submission })).ok()).toBe(true)
  await page.reload()
  await page.getByRole('button', { name: 'Start review' }).click()
  await page.getByRole('button', { name: 'Approve' }).click()
  await page.getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('dialog', { name: 'Convert to employee' }).getByRole('button', { name: 'Convert to employee' }).click()
  await page.getByRole('link', { name: 'View employee' }).click()
  await expect(page.getByRole('heading', { name: candidateName })).toBeVisible()
  // The profile was copied from the candidate.
  await expect(page.getByText('021 555 0100', { exact: true })).toBeVisible()

  // Edit the profile.
  await page.getByRole('button', { name: 'Edit profile' }).click()
  const editSheet = page.getByRole('dialog', { name: 'Edit profile' })
  await editSheet.getByLabel('Phone', { exact: true }).fill('021 555 0123')
  await editSheet.getByRole('button', { name: 'Save changes' }).click()
  await expect(editSheet).toBeHidden()
  await expect(page.getByText('021 555 0123', { exact: true })).toBeVisible()

  // Upload a PDF: each upload adds a document.
  await page.getByLabel('Document type').selectOption({ label: 'Qualifications' })
  await page.getByLabel('PDF file').setInputFiles({ name: 'certificate.pdf', mimeType: 'application/pdf', buffer: pdfBytes })
  await page.getByRole('button', { name: 'Upload', exact: true }).click()
  await expect(page.getByRole('row', { name: /certificate\.pdf/ })).toBeVisible()

  // Assign to both sites.
  await assign(page, siteA, 'Supervisor')
  await assign(page, siteB, 'Cover')

  // The employee list filters by each site.
  await page.getByRole('navigation').getByRole('link', { name: 'Employees' }).click()
  for (const site of [siteA, siteB]) {
    await page.getByLabel('Filter by site').selectOption({ label: site })
    await expect(page.getByRole('link', { name: candidateName, exact: true })).toBeVisible()
  }

  // End the assignment at site A.
  await page.getByRole('link', { name: candidateName, exact: true }).click()
  await page.getByRole('button', { name: `End assignment at ${siteA}`, exact: true }).click()
  const endDialog = page.getByRole('dialog', { name: 'End assignment' })
  await endDialog.getByLabel('End date').fill('2026-01-20')
  await endDialog.getByRole('button', { name: 'End assignment', exact: true }).click()
  await expect(endDialog).toBeHidden()
  await expect(page.getByRole('row', { name: new RegExp(siteA) }).getByText('Ended', { exact: true })).toBeVisible()
  await expect(page.getByRole('row', { name: new RegExp(siteB) }).getByText('Active', { exact: true })).toBeVisible()

  // The list now finds the employee only at site B.
  await page.getByRole('navigation').getByRole('link', { name: 'Employees' }).click()
  await page.getByLabel('Filter by site').selectOption({ label: siteA })
  // Wait for the filtered result itself, not just a missing link (which also holds while loading).
  await expect(page.getByText('No employees at this site')).toBeVisible()
  await expect(page.getByRole('link', { name: candidateName, exact: true })).toBeHidden()
  await page.getByLabel('Filter by site').selectOption({ label: siteB })
  await expect(page.getByRole('link', { name: candidateName, exact: true })).toBeVisible()

  // Site pages: A lists the assignment as ended, B as active.
  await page.getByRole('link', { name: candidateName, exact: true }).click()
  await page.getByRole('link', { name: siteA, exact: true }).click()
  await expect(page.getByRole('heading', { name: siteA })).toBeVisible()
  const rowA = page.getByRole('row', { name: new RegExp(candidateName) })
  await expect(rowA.getByText('Ended', { exact: true })).toBeVisible()
  await expect(rowA.getByText('Supervisor', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: `End assignment of ${candidateName}` })).toBeHidden()

  await rowA.getByRole('link', { name: candidateName, exact: true }).click()
  await page.getByRole('link', { name: siteB, exact: true }).click()
  await expect(page.getByRole('heading', { name: siteB })).toBeVisible()
  const rowB = page.getByRole('row', { name: new RegExp(candidateName) })
  await expect(rowB.getByText('Active', { exact: true })).toBeVisible()
  await expect(rowB.getByText('Cover', { exact: true })).toBeVisible()

  // The employee history lists the steps.
  await rowB.getByRole('link', { name: candidateName, exact: true }).click()
  const steps = page.getByRole('list', { name: 'History' }).getByRole('listitem')
  await expect(steps.filter({ hasText: 'Profile updated' })).toHaveCount(1)
  await expect(steps.filter({ hasText: 'Document uploaded' })).toHaveCount(1)
  await expect(steps.filter({ hasText: 'Assigned to a site' })).toHaveCount(2)
  await expect(steps.filter({ hasText: 'Site assignment ended' })).toHaveCount(1)
  await expect(steps.filter({ hasText: `Site: ${siteA}` })).toHaveCount(2)
})
