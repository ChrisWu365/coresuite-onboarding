import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { alpha, beta, openMenu, pastDue, resetScene, scene, serve, suspended, switchButton, workspaceButton } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { loadHome } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

describe('the switcher', () => {
  it('AC-37.4 AC-45.7 offers no menu to a user with one company', async () => {
    serve()
    renderApp('/app/sites')

    await screen.findByRole('heading', { name: 'Sites' })
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
  })

  it('AC-29.31 lists every company with the current one ticked, and switching opens the dashboard afresh', async () => {
    scene.tenants = [alpha, beta]
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))
    const menu = await screen.findByRole('menu')
    const items = within(menu).getAllByRole('menuitemradio')
    expect(items.map((item) => [item.textContent, item.getAttribute('aria-checked')])).toEqual([
      ['Alpha Ltd', 'true'],
      ['Beta Ltd', 'false'],
    ])
    fireEvent.click(items[1]!)

    expect(sessionStorage.getItem('coresuite.company')).toBe('t-beta')
    expect(loadHome).toHaveBeenCalledOnce()
  })

  it('AC-29.31 does nothing when the company already in use is chosen again', async () => {
    scene.tenants = [alpha, beta]
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))
    fireEvent.click(within(await screen.findByRole('menu')).getByRole('menuitemradio', { name: 'Alpha Ltd' }))

    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-29.31 opens in the company chosen in this tab after a reload', async () => {
    scene.tenants = [alpha, beta]
    sessionStorage.setItem('coresuite.company', 't-beta')
    serve()
    renderApp('/app/sites')

    await switchButton('Beta Ltd')
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.some((call) => (call[0] as Request).headers.get('X-Tenant-Id') === 't-beta')).toBe(true))
  })

  it('AC-37.12 marks the companies without access, and choosing one opens its blocked page', async () => {
    scene.tenants = [alpha, suspended]
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))
    const blocked = within(await screen.findByRole('menu')).getByRole('menuitemradio', { name: /Summit Ltd/ })
    expect(blocked.textContent).toContain('No access')
    fireEvent.click(blocked)
    expect(localStorage.getItem('coresuite.company.last')).toBe('t-susp')
  })

  it('AC-29.31 works from the icon rail', async () => {
    scene.tenants = [alpha, beta]
    localStorage.setItem('coresuite.sidebar-collapsed', 'true')
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Alpha Ltd'))

    expect(await screen.findByRole('menu')).toBeTruthy()
  })

  it('AC-29.31 works inside the drawer, which is itself a dialog', async () => {
    scene.tenants = [alpha, beta]
    serve()
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Open menu' }))

    const drawer = await screen.findByRole('dialog')
    openMenu(await waitFor(() => within(drawer).getByRole('button', { name: workspaceButton('Alpha Ltd') })))
    fireEvent.click(await screen.findByRole('menuitemradio', { name: 'Beta Ltd' }))

    expect(loadHome).toHaveBeenCalledOnce()
  })
})

describe('the past-due banner', () => {
  it('AC-29.13 AC-37.11 shows a warning above the page, with full access and no way to close it', async () => {
    scene.tenants = [pastDue]
    serve()
    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
    const banner = screen.getByText('Payment for CoreSuite is overdue').closest('[data-slot="alert"]')!
    expect(banner.textContent).toContain('You can keep working as usual.')
    expect(within(banner as HTMLElement).queryByRole('button')).toBeNull()
  })

  it('AC-37.11 is shown on another admin page too', async () => {
    scene.tenants = [pastDue]
    serve()
    renderApp('/app/employees')
    expect(await screen.findByText('Payment for CoreSuite is overdue')).toBeTruthy()
  })

  it('AC-37.11 is absent when the company is in good standing', async () => {
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    expect(screen.queryByText('Payment for CoreSuite is overdue')).toBeNull()
  })
})
