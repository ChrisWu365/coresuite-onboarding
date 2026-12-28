import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { alpha, beta, openMenu, resetScene, scene, serve, suspended, switchButton, workspaceButton } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'
import { loadHome } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  localStorage.clear()
  sessionStorage.clear()
  vi.clearAllMocks()
})

const sidebar = async () => within(await screen.findByRole('complementary'))
const entries = (menu: HTMLElement) => within(menu).getAllByRole('menuitemradio').map((item) => [item.textContent, item.getAttribute('aria-checked')])

describe('the workspace menu', () => {
  it('AC-45.7 names the one company as plain text, without a menu, for an account without the platform right', async () => {
    serve()
    renderApp('/app/sites')

    expect(await (await sidebar()).findByText('Alpha Ltd')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
  })

  it('AC-45.7 AC-45.15 keeps the name of the one company readable in the icon rail', async () => {
    localStorage.setItem('coresuite.sidebar-collapsed', 'true')
    serve()
    renderApp('/app/sites')

    expect(await (await sidebar()).findByRole('img', { name: 'Alpha Ltd' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
  })

  it('AC-45.8 AC-45.9 lists the companies and no "Platform Admin" for an account without the right', async () => {
    scene.tenants = [alpha, suspended]
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))
    const menu = await screen.findByRole('menu', { name: 'Workspaces' })

    expect(within(menu).getByText('Your companies')).toBeTruthy()
    expect(entries(menu)).toEqual([
      ['Alpha Ltd', 'true'],
      ['Summit LtdNo access', 'false'],
    ])
    expect(within(menu).queryByText('Platform Admin')).toBeNull()
  })

  it('AC-45.9 offers "Platform Admin", set apart, also with one company, and goes to the console without a page load', async () => {
    servePlatform({ tenants: [alpha] })
    const router = renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))
    const menu = await screen.findByRole('menu', { name: 'Workspaces' })
    expect(within(menu).getByRole('separator')).toBeTruthy()
    expect(entries(menu)).toEqual([
      ['Alpha Ltd', 'true'],
      ['Platform Admin', 'false'],
    ])
    fireEvent.click(within(menu).getByRole('menuitemradio', { name: 'Platform Admin' }))

    expect(await screen.findByRole('heading', { name: 'Companies' })).toBeTruthy()
    expect(router.state.location.pathname).toBe('/platform')
    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-45.1 has no "Platform" item in the company navigation, even with the platform right', async () => {
    servePlatform({ tenants: [alpha] })
    renderApp('/app/sites')
    await switchButton('Alpha Ltd')

    const main = within(screen.getByRole('navigation', { name: 'Main' }))
    expect(main.queryByRole('link', { name: /Platform/ })).toBeNull()
  })

  it('AC-45.15 works from the icon rail by keyboard, and Escape returns focus to the button', async () => {
    localStorage.setItem('coresuite.sidebar-collapsed', 'true')
    scene.tenants = [alpha, beta]
    serve()
    renderApp('/app/sites')
    const button = await switchButton('Alpha Ltd')
    button.focus()

    openMenu(button)
    const menu = await screen.findByRole('menu', { name: 'Workspaces' })
    fireEvent.keyDown(menu, { key: 'Escape' })

    await waitFor(() => expect(screen.queryByRole('menu')).toBeNull())
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: workspaceButton('Alpha Ltd') })))
  })

  it('AC-45.15 offers "Platform Admin" in the drawer by keyboard', async () => {
    servePlatform({ tenants: [alpha] })
    const router = renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Open menu' }))
    const drawer = await screen.findByRole('dialog', { name: 'Main menu' })

    openMenu(await waitFor(() => within(drawer).getByRole('button', { name: workspaceButton('Alpha Ltd') })))
    fireEvent.keyDown(await screen.findByRole('menuitemradio', { name: 'Platform Admin' }), { key: 'Enter' })

    await waitFor(() => expect(router.state.location.pathname).toBe('/platform'))
  })
})
