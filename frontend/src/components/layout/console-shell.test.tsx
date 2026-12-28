import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { alpha, beta, openMenu, requests, suspended, switchButton, workspaceButton } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { mockApiResponse, renderApp } from '@/test/render-app'
import { loadHome } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(() => vi.mocked(signOut).mockResolvedValue())

afterEach(() => {
  setActiveTenant(null)
  localStorage.clear()
  sessionStorage.clear()
  vi.clearAllMocks()
})

const console_ = () => screen.findByRole('navigation', { name: 'Platform' })
const tenantIds = () => requests().map((request) => request.headers.get('X-Tenant-Id')).filter(Boolean)

async function toConsole(company: string) {
  openMenu(await switchButton(company))
  fireEvent.click(await screen.findByRole('menuitemradio', { name: 'Platform Admin' }))
  await console_()
}

describe('the console sidebar', () => {
  it('AC-45.2 holds "Companies" only, with a chip, and nothing of the company sidebar', async () => {
    servePlatform()
    renderApp('/platform')

    const nav = await console_()
    expect(within(nav).getAllByRole('link').map((link) => [link.textContent, link.getAttribute('aria-current')])).toEqual([['Companies', 'page']])
    expect(screen.getByRole('complementary')).toBeTruthy()
    expect(screen.queryByRole('navigation', { name: 'Main' })).toBeNull()
    expect(screen.getByText('Platform')).toBeTruthy()
  })

  it('AC-45.2 has the collapse and the phone drawer of the company shell', async () => {
    servePlatform()
    renderApp('/platform')
    await console_()

    fireEvent.click(screen.getByRole('button', { name: 'Collapse menu' }))
    expect(screen.getByRole('link', { name: 'Back to Alpha Ltd' })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Open menu' }))

    const drawer = within(await screen.findByRole('dialog', { name: 'Main menu' }))
    expect(drawer.getByRole('link', { name: 'Companies' })).toBeTruthy()
    expect(await drawer.findByRole('button', { name: workspaceButton('Platform Admin') })).toBeTruthy()
  })

  it('AC-45.10 lists only the member\'s companies, those without access marked, ticks the console, and opens a chosen one', async () => {
    servePlatform({ tenants: [alpha, suspended] })
    renderApp('/platform')

    openMenu(await switchButton('Platform Admin'))
    const menu = await screen.findByRole('menu', { name: 'Workspaces' })
    const items = within(menu).getAllByRole('menuitemradio')
    expect(items.map((item) => [item.textContent, item.getAttribute('aria-checked')])).toEqual([
      ['Alpha Ltd', 'false'],
      ['Summit LtdNo access', 'false'],
      ['Platform Admin', 'true'],
    ])
    fireEvent.click(items[0]!)

    expect(sessionStorage.getItem('coresuite.company')).toBe('t-alpha')
    expect(loadHome).toHaveBeenCalledOnce()
  })

  it('AC-45.10 works with no company: it says so, has no way back, and signs out', async () => {
    servePlatform({ tenants: [] })
    renderApp('/platform')
    await console_()

    expect(screen.queryByRole('link', { name: /^Back to/ })).toBeNull()
    openMenu(await switchButton('Platform Admin'))
    expect(await screen.findByText('You do not belong to a company.')).toBeTruthy()
    expect(screen.getAllByRole('menuitemradio')).toHaveLength(1)
  })

  it('AC-45.3 AC-45.14 keeps sign-out reachable when `me` cannot be loaded', async () => {
    mockApiResponse(500, { title: 'Boom' })
    renderApp('/platform')

    expect(await screen.findByText('Boom')).toBeTruthy()
    expect(screen.queryByRole('complementary')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(signOut).toHaveBeenCalledOnce()
  })
})

describe('back to the company', () => {
  it('AC-45.11 opens the company used last, B, not the first by name, without a page load', async () => {
    sessionStorage.setItem('coresuite.company', 't-beta') // A was switched to B: a page load that reads this
    servePlatform({ tenants: [alpha, beta] })
    const router = renderApp('/app/sites')
    await toConsole('Beta Ltd')
    localStorage.setItem('coresuite.company.last', 't-alpha') // another tab: this tab's own choice wins

    fireEvent.click(screen.getByRole('link', { name: 'Back to Beta Ltd' }))

    await switchButton('Beta Ltd')
    expect(router.state.location.pathname).toBe('/app')
    expect(new Set(tenantIds())).toEqual(new Set(['t-beta']))
    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-45.11 loads the page afresh when another company would open over the data of the one left behind', async () => {
    // With storage blocked a choice is not kept: B was asked for by the address, the way back can only offer the default, A.
    for (const method of ['getItem', 'setItem'] as const) {
      vi.spyOn(Storage.prototype, method).mockImplementation(() => {
        throw new Error('blocked')
      })
    }
    window.history.replaceState(null, '', '/app/sites?company=t-beta')
    servePlatform({ tenants: [alpha, beta] })
    renderApp('/app/sites')
    await toConsole('Beta Ltd')

    fireEvent.click(screen.getByRole('link', { name: 'Back to Alpha Ltd' }))

    await waitFor(() => expect(loadHome).toHaveBeenCalledOnce())
    expect(tenantIds()).not.toContain('t-alpha')
    vi.restoreAllMocks()
    window.history.replaceState(null, '', '/')
  })

  it('AC-45.11 names the company without using up ?company= or writing storage', async () => {
    window.history.replaceState(null, '', '/platform?company=t-beta')
    localStorage.setItem('coresuite.company.last', 't-beta')
    const write = vi.spyOn(Storage.prototype, 'setItem')
    servePlatform({ tenants: [alpha, beta] })
    renderApp('/platform')

    expect(await screen.findByRole('link', { name: 'Back to Beta Ltd' })).toBeTruthy()
    expect(window.location.search).toBe('?company=t-beta')
    expect(write.mock.calls.filter(([key]) => key.startsWith('coresuite.company'))).toEqual([])
    write.mockRestore()
    window.history.replaceState(null, '', '/')
  })
})
