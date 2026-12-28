import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { openAccountMenu, resetScene, serve } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  localStorage.clear()
  vi.clearAllMocks()
})

const names = (menu: HTMLElement) => within(menu).getAllByRole('menuitem').map((item) => item.textContent)

describe('the account menu', () => {
  it('AC-45.13 shows email and role and offers Account security, Leave company and Sign out; nothing of it outside the menu', async () => {
    serve()
    renderApp('/app/sites')
    const aside = within(await screen.findByRole('complementary'))
    const trigger = await aside.findByRole('button', { name: 'Account: admin@example.com' })
    expect(trigger.textContent).toContain('Owner')
    expect(screen.queryByText('Leave company')).toBeNull()
    expect(screen.queryByText('Sign out')).toBeNull()

    const menu = await openAccountMenu()

    expect(menu.textContent).toContain('Signed in asadmin@example.comOwner')
    expect(names(menu)).toEqual(['Account security', 'Leave company', 'Sign out'])
    expect(within(menu).getByRole('menuitem', { name: 'Account security' }).getAttribute('href')).toBe('/account/security')
    fireEvent.click(within(menu).getByRole('menuitem', { name: 'Sign out' }))
    expect(signOut).toHaveBeenCalledOnce()
  })

  it.each(['full', 'rail'])('AC-45.15 opens by keyboard in the %s sidebar, and Escape returns focus', async (mode) => {
    localStorage.setItem('coresuite.sidebar-collapsed', String(mode === 'rail'))
    serve()
    renderApp('/app/sites')

    const menu = await openAccountMenu()
    fireEvent.keyDown(menu, { key: 'Escape' })

    await waitFor(() => expect(screen.queryByRole('menu')).toBeNull())
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Account: admin@example.com' })))
  })

  it('AC-45.13 AC-45.15 opens the leave dialog from the menu by keyboard, and closing it returns focus to the account button', async () => {
    serve()
    renderApp('/app/sites')
    const menu = await openAccountMenu()

    fireEvent.keyDown(within(menu).getByRole('menuitem', { name: 'Leave company' }), { key: 'Enter' })
    const dialog = await screen.findByRole('dialog', { name: 'Leave Alpha Ltd?' })
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Account: admin@example.com' })))
  })

  it('AC-45.15 works inside the drawer', async () => {
    serve()
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Open menu' }))
    const drawer = within(await screen.findByRole('dialog', { name: 'Main menu' }))

    expect(names(await openAccountMenu(drawer))).toEqual(['Account security', 'Leave company', 'Sign out'])
  })

  it('AC-45.14 offers no "Leave company" in the console and names the role "Platform administrator"', async () => {
    servePlatform()
    renderApp('/platform')

    const menu = await openAccountMenu()

    expect(menu.textContent).toContain('Platform administrator')
    expect(names(menu)).toEqual(['Account security', 'Sign out'])
  })
})
