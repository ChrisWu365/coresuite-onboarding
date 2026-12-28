import { fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { alpha, beta, expired, openMenu, refused, resetScene, scene, serve, suspended, switchButton } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { adminUser, renderApp } from '@/test/render-app'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  sessionStorage.clear()
  vi.clearAllMocks()
})

describe('the way to the console from a page without the company', () => {
  it.each([
    ['suspended', [suspended]],
    ['expired', [expired]],
    ['no-company', []],
  ])('AC-45.12 offers "Open Platform Admin" on the %s page, only with the platform right', async (_name, tenants) => {
    servePlatform({ tenants })
    const router = renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('link', { name: 'Open Platform Admin' }))

    expect(await screen.findByRole('navigation', { name: 'Platform' })).toBeTruthy()
    expect(router.state.location.pathname).toBe('/platform')
  })

  it('AC-45.12 also has "Platform Admin" in the menu of a blocked page with one company', async () => {
    servePlatform({ tenants: [suspended] })
    renderApp('/app/sites')

    openMenu(await switchButton('Summit Ltd'))

    expect(await screen.findByRole('menuitemradio', { name: 'Platform Admin' })).toBeTruthy()
  })

  it('AC-45.12 has no menu on the no-company page', async () => {
    servePlatform({ tenants: [] })
    renderApp('/app/sites')

    await screen.findByRole('link', { name: 'Open Platform Admin' })
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
  })

  it.each([
    ['suspended', [suspended]],
    ['no-company', []],
  ])('AC-45.12 offers neither on the %s page without the platform right', async (_name, tenants) => {
    scene.tenants = tenants
    serve()
    renderApp('/app/sites')

    await screen.findByRole('button', { name: 'Check again' })
    await waitFor(() => expect(screen.queryByRole('link', { name: 'Open Platform Admin' })).toBeNull())
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
  })

  it.each([true, false])('AC-45.12 on "You no longer have access", with the platform right: %s', async (platform) => {
    scene.tenants = [alpha, beta]
    scene.meReply = () => ({ status: 200, body: { ...adminUser, tenants: scene.tenants, isPlatformAdmin: platform } })
    sessionStorage.setItem('coresuite.company', 't-alpha')
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.tenants = [beta]
    scene.other = (path) => (path === '/api/admin/employees' ? refused('tenant_forbidden') : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
    await screen.findByRole('heading', { name: 'You no longer have access to Alpha Ltd' })

    expect(screen.queryByRole('link', { name: 'Open Platform Admin' }) !== null).toBe(platform)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Switch workspace' }).getAttribute('aria-haspopup')).toBe('menu'))
    openMenu(screen.getByRole('button', { name: 'Switch workspace' }))
    await screen.findByRole('menu', { name: 'Workspaces' })
    expect(screen.queryByRole('menuitemradio', { name: 'Platform Admin' }) !== null).toBe(platform)
  })
})
