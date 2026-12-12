import { expect, test, type Page } from '@playwright/test'

const email = process.env.ADMIN_EMAIL
const password = process.env.ADMIN_PASSWORD

test.beforeAll(() => {
  if (!email || !password) throw new Error('Set ADMIN_EMAIL and ADMIN_PASSWORD to the seeded admin account of the stack under test.')
})

async function signIn(page: Page) {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Sign in to CoreSuite' })).toBeVisible()
  await page.getByLabel('Email').fill(email!)
  await page.getByLabel('Password').fill(password!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/$/)
}

test('AC-21.6 the admin collapses the sidebar to the icon rail and it stays collapsed after a reload', async ({ page }) => {
  await signIn(page)
  const main = page.getByRole('navigation', { name: 'Main' })
  await expect(main.getByRole('link', { name: 'Dashboard' })).toHaveAttribute('aria-current', 'page')

  await page.getByRole('button', { name: 'Collapse menu' }).click()
  await expect(page.getByRole('button', { name: 'Expand menu' })).toBeVisible()
  await expect(main.getByText('People')).toBeHidden()
  // The rail keeps every item's name and the current page.
  await expect(main.getByRole('link', { name: 'Employees' })).toBeVisible()
  await expect(main.getByRole('link', { name: 'Dashboard' })).toHaveAttribute('aria-current', 'page')

  await page.reload()
  await expect(page.getByRole('button', { name: 'Expand menu' })).toBeVisible()

  await page.getByRole('button', { name: 'Expand menu' }).click()
  await expect(page.getByRole('button', { name: 'Collapse menu' })).toBeVisible()
  await expect(main.getByText('People')).toBeVisible()
})

test('AC-21.7 below 1024 px the menu button opens the navigation as a drawer that closes when an item is chosen', async ({ page }) => {
  await page.setViewportSize({ width: 800, height: 900 })
  await signIn(page)
  await expect(page.getByRole('complementary')).toBeHidden()

  await page.getByRole('button', { name: 'Open menu' }).click()
  const drawer = page.getByRole('dialog', { name: 'Main menu' })
  await expect(drawer).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(drawer).toBeHidden()

  await page.getByRole('button', { name: 'Open menu' }).click()
  await drawer.getByRole('link', { name: 'Employees' }).click()
  await expect(page).toHaveURL(/\/employees$/)
  await expect(drawer).toBeHidden()
  await expect(page.getByRole('heading', { level: 1, name: 'Employees' })).toBeVisible()
})

/** Tabs until the control has focus: the keyboard-only route to a control, without relying on its position. */
async function tabTo(page: Page, name: string) {
  const control = page.getByRole('button', { name })
  for (let presses = 0; presses < 40; presses++) {
    if ((await control.and(page.locator(':focus')).count()) > 0) return control
    await page.keyboard.press('Tab')
  }
  throw new Error(`Could not reach "${name}" with the Tab key`)
}

test('AC-21.10 AC-21.6 the sidebar collapses from the keyboard and the focused button shows an outline', async ({ page }) => {
  await signIn(page)

  const collapse = await tabTo(page, 'Collapse menu')
  await expect(collapse).toBeFocused()
  await expect(collapse).not.toHaveCSS('outline-style', 'none')
  await page.keyboard.press('Enter')

  await expect(page.getByRole('button', { name: 'Expand menu' })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Main' }).getByText('People')).toBeHidden()
})

test('AC-21.10 AC-21.7 the drawer opens from the keyboard and Escape closes it', async ({ page }) => {
  await page.setViewportSize({ width: 800, height: 900 })
  await signIn(page)

  const menu = await tabTo(page, 'Open menu')
  await expect(menu).not.toHaveCSS('outline-style', 'none')
  await page.keyboard.press('Enter')
  const drawer = page.getByRole('dialog', { name: 'Main menu' })
  await expect(drawer).toBeVisible()

  await page.keyboard.press('Escape')
  await expect(drawer).toBeHidden()
})

test('AC-21.2 the fonts are served from the app origin, Inter from /fonts/', async ({ page }) => {
  const fontRequests: string[] = []
  const otherOrigins = new Set<string>()
  page.on('request', (request) => {
    if (request.resourceType() === 'font') fontRequests.push(request.url())
    otherOrigins.add(new URL(request.url()).origin)
  })

  await signIn(page)
  await expect(page.getByRole('heading', { level: 1, name: 'Dashboard' })).toBeVisible()
  await expect.poll(() => fontRequests.length).toBeGreaterThan(0)

  const origin = new URL(page.url()).origin
  for (const url of fontRequests) expect(new URL(url).origin).toBe(origin)
  expect(fontRequests.some((url) => new URL(url).pathname.startsWith('/fonts/'))).toBe(true)
  // No page load reaches a font host, or any host other than the app's own.
  expect([...otherOrigins].filter((other) => /fonts\.(googleapis|gstatic)\.com/.test(other))).toEqual([])
})
