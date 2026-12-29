import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { openAccountMenu } from '@/test/company-access'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()
})

afterEach(() => {
  vi.restoreAllMocks()
  localStorage.clear()
})

describe('AppShell', () => {
  it('lists every navigation item, with Dashboard, Candidates, Employees, Sites, Contract templates, H&S documents, Email templates, Members, Roles, Export data and Email log as the only links (AC-47.1, AC-47.2)', async () => {
    renderApp('/app/sites')

    // The navigation lists only the pages; Account security is in the account menu (AC-45.13).
    const navigation = within(await screen.findByRole('navigation', { name: 'Main' }))
    const links = navigation.getAllByRole('link')
    expect(links.map((link) => [link.textContent, link.getAttribute('href')])).toEqual([
      ['Dashboard', '/app'],
      ['Candidates', '/app/candidates'],
      ['Employees', '/app/employees'],
      ['Sites', '/app/sites'],
      ['Contract templates', '/app/contracts'],
      ['H&S documents', '/app/hs-documents'],
      ['Email templates', '/app/email-templates'],
      ['Members', '/app/members'],
      ['Roles', '/app/roles'],
      ['Export data', '/app/export'],
      ['Email log', '/app/email-outbox'],
    ])
  })

  it('AC-21.6 names the main navigation and marks only the current page', async () => {
    renderApp('/app/sites')

    const nav = within(await screen.findByRole('navigation', { name: 'Main' }))
    expect(nav.getByRole('link', { name: 'Sites' }).getAttribute('aria-current')).toBe('page')
    expect(nav.getByRole('link', { name: 'Employees' }).getAttribute('aria-current')).toBeNull()
  })

  it('AC-21.5 has no top bar: the page title and its primary action sit in the page', async () => {
    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { level: 1, name: 'Sites' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'New site' })).toBeTruthy()
    expect(screen.queryByRole('banner')).toBeNull()
  })

  it('shows the signed-in user at the bottom of the sidebar', async () => {
    renderApp('/app/sites')

    const sidebar = within(await screen.findByRole('complementary'))
    expect(await sidebar.findByText('admin@example.com')).toBeTruthy()
    expect(within(await openAccountMenu(sidebar)).getByRole('menuitem', { name: 'Sign out' })).toBeTruthy()
  })
})

describe('Sidebar collapse', () => {
  it('AC-21.6 collapses to an icon rail whose items keep their names and the current page, and expands again', async () => {
    renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Collapse menu' }))

    const sidebar = within(screen.getByRole('complementary'))
    expect(sidebar.queryByText('People')).toBeNull()
    expect(sidebar.getByRole('link', { name: 'Sites' }).getAttribute('aria-current')).toBe('page')
    expect(sidebar.getByRole('link', { name: 'Employees' })).toBeTruthy()
    expect(sidebar.getByRole('button', { name: 'Account: admin@example.com' })).toBeTruthy()

    fireEvent.click(sidebar.getByRole('button', { name: 'Expand menu' }))
    expect(sidebar.getByText('People')).toBeTruthy()
  })

  it('AC-21.6 remembers the choice after a reload (a fresh mount)', async () => {
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Collapse menu' }))
    expect(localStorage.getItem('coresuite.sidebar-collapsed')).toBe('true')
    document.body.innerHTML = ''

    renderApp('/app/sites')
    expect(await screen.findByRole('button', { name: 'Expand menu' })).toBeTruthy()
  })

  it('AC-21.6 still works when storage throws', async () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Collapse menu' }))
    expect(screen.getByRole('button', { name: 'Expand menu' })).toBeTruthy()
  })
})

describe('Drawer (below 1024 px)', () => {
  it('opens from the menu button, navigates and closes when an item is chosen', async () => {
    const router = renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Open menu' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Main menu' }))
    fireEvent.click(drawer.getByRole('link', { name: 'Employees' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(router.state.location.pathname).toBe('/app/employees')
  })

  it('closes with Escape', async () => {
    renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Open menu' }))
    const dialog = await screen.findByRole('dialog', { name: 'Main menu' })
    fireEvent.keyDown(dialog, { key: 'Escape' })

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})
