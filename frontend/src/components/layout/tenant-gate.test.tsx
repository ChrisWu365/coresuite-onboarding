import { focusManager } from '@tanstack/react-query'
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { getAccessToken, signOut } from '@/auth/userManager'
import { adminUser, mockApi, renderApp } from '@/test/render-app'
import { inRole } from '@/test/roles'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

const requests = () => vi.mocked(fetch).mock.calls.map((call) => call[0] as Request)

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  vi.mocked(signOut).mockResolvedValue()
})

afterEach(() => setActiveTenant(null))

/** Serves /me from `me()` and an empty list for everything else; the answer can change between calls. */
function serveMe(me: () => { status: number; body?: unknown }) {
  vi.mocked(fetch).mockImplementation((input) => {
    const url = new URL((input as Request).url)
    const answer = url.pathname === '/api/admin/me' ? me() : { status: 200, body: emptyBody(url.pathname) }
    return Promise.resolve(
      new Response(answer.body === undefined ? null : JSON.stringify(answer.body), {
        status: answer.status,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
  })
}

const meRequests = () => requests().filter((r) => new URL(r.url).pathname === '/api/admin/me')

/** A minute and a bit later, the user comes back to the window: what a stale query refetches on. */
async function returnToWindowLater() {
  vi.setSystemTime(Date.now() + 90_000)
  await act(async () => {
    focusManager.setFocused(false)
    focusManager.setFocused(true)
    await new Promise((resolve) => setTimeout(resolve, 50)) // lets a refetch, if one starts, settle
  })
}

describe('tenant chosen once per page load', () => {
  afterEach(() => vi.useRealTimers())

  const tenantA = { id: 'tenant-a', name: 'Beta Ltd', status: 'Active' as const, hasAccess: true, ...inRole() }
  const tenantB = { id: 'tenant-b', name: 'Alpha Ltd', status: 'Active' as const, hasAccess: true, ...inRole() }

  it('AC-29.30 sends no second /me request on a window focus after a minute', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants: [tenantA] } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    await returnToWindowLater()

    expect(meRequests()).toHaveLength(1)
  })

  it('AC-29.30 keeps the page mounted when /me would now fail', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    let failing = false
    serveMe(() => (failing ? { status: 500, body: { title: 'Boom' } } : { status: 200, body: { ...adminUser, tenants: [tenantA] } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    failing = true
    await returnToWindowLater()

    expect(screen.getByRole('heading', { name: 'Sites' })).toBeTruthy()
    expect(screen.queryByText('Boom')).toBeNull()
  })

  it('AC-29.30 keeps the original tenant when /me would now list an earlier one', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    let tenants = [tenantA]
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    tenants = [tenantB, tenantA]
    await returnToWindowLater()
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
    await screen.findByRole('heading', { name: 'Employees' })

    const admin = requests().filter((r) => new URL(r.url).pathname.startsWith('/api/admin/') && !r.url.endsWith('/me'))
    expect(admin.length).toBeGreaterThan(1)
    for (const request of admin) expect(request.headers.get('X-Tenant-Id')).toBe('tenant-a')
  })
})

describe('tenant gate', () => {
  it('AC-29.30 sends no admin request before the tenant is known, then the first of several tenants on every one', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    // The mock answers /me with the shared admin; give it several companies, sorted by name by the server.
    adminUser.tenants.push({ id: 'second-tenant', name: 'Zed Ltd', status: 'Active', hasAccess: true, ...inRole() })
    try {
      renderApp('/app/sites')
      expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
      await waitFor(() => expect(requests().some((r) => r.url.endsWith('/attention-counts'))).toBe(true))

      const sent = requests()
      const meIndex = sent.findIndex((r) => new URL(r.url).pathname === '/api/admin/me')
      expect(meIndex).toBe(0)
      expect(sent.filter((r) => new URL(r.url).pathname === '/api/admin/me')).toHaveLength(1)
      for (const request of sent.slice(1)) expect(request.headers.get('X-Tenant-Id')).toBe(adminUser.tenants[0]!.id)
    } finally {
      adminUser.tenants.pop()
    }
  })

  it('AC-29.41 shows the no-company page with a sign out button and loads nothing else', async () => {
    const original = adminUser.tenants.splice(0)
    try {
      mockApi(() => ({ status: 200, body: [] }))
      renderApp('/app/sites')

      expect(await screen.findByText('You do not belong to a company yet.')).toBeTruthy()
      expect(screen.queryByRole('complementary')).toBeNull()
      fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
      expect(signOut).toHaveBeenCalledOnce()
      expect(requests().map((r) => new URL(r.url).pathname)).toEqual(['/api/admin/me'])
    } finally {
      adminUser.tenants.push(...original)
    }
  })

  it('AC-29.30 shows the /me error with a retry that loads the app', async () => {
    vi.mocked(fetch).mockImplementation(() =>
      Promise.resolve(new Response(JSON.stringify({ title: 'Boom' }), { status: 500, headers: { 'Content-Type': 'application/json' } })),
    )
    renderApp('/app/sites')

    expect(await screen.findByText('Boom')).toBeTruthy()
    expect(screen.queryByRole('complementary')).toBeNull()
    mockApi(() => ({ status: 200, body: [] }))
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  })

  it('AC-29.30 offers "Sign in again" when a fresh token is rejected', async () => {
    sessionStorage.setItem('coresuite.auth.redirected-after-401', '1')
    vi.mocked(fetch).mockImplementation(() => Promise.resolve(new Response(null, { status: 401 })))
    window.history.replaceState(null, '', '/app/sites?x=1')
    renderApp('/app/sites')

    expect(await screen.findByText('Your session was rejected by the server.')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in again' }).getAttribute('href')).toBe('/app/sites?x=1')
    window.history.replaceState(null, '', '/')
  })

  it('AC-29.30 never calls /me on a public portal path', async () => {
    mockApi(() => ({ status: 200, body: {} }))
    renderApp('/onboard/some-token')

    await waitFor(() => expect(fetch).toHaveBeenCalled())
    expect(requests().some((r) => new URL(r.url).pathname === '/api/admin/me')).toBe(false)
  })
})

describe('the company used last in this browser', () => {
  const two = [
    { id: 'tenant-a', name: 'Alpha Ltd', status: 'Active' as const, hasAccess: true, ...inRole() },
    { id: 'tenant-b', name: 'Beta Ltd', status: 'Active' as const, hasAccess: true, ...inRole() },
  ]

  it('AC-37.9 is written when the page loads, for this tab and for the browser', async () => {
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants: two } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    expect(sessionStorage.getItem('coresuite.company')).toBe('tenant-a')
    expect(localStorage.getItem('coresuite.company.last')).toBe('tenant-a')
  })

  it.each([
    ['the window gets focus', () => window.dispatchEvent(new Event('focus'))],
    ['the tab becomes visible again', () => document.dispatchEvent(new Event('visibilitychange'))],
  ])('AC-37.9 is written again when %s, after another tab switched company', async (_name, comeBack) => {
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants: two } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    localStorage.setItem('coresuite.company.last', 'tenant-b') // the other tab's switch

    comeBack()

    expect(localStorage.getItem('coresuite.company.last')).toBe('tenant-a')
  })

  it('AC-29.31 coming back to the window while a switch is still loading does not undo the switch', async () => {
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants: two } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    sessionStorage.setItem('coresuite.company', 'tenant-b') // this tab's switch, its page load not finished yet

    window.dispatchEvent(new Event('focus'))

    expect(sessionStorage.getItem('coresuite.company')).toBe('tenant-b')
  })

  it('AC-37.9 is not written when the tab is hidden', async () => {
    serveMe(() => ({ status: 200, body: { ...adminUser, tenants: two } }))
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    localStorage.setItem('coresuite.company.last', 'tenant-b')
    const hidden = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden')

    document.dispatchEvent(new Event('visibilitychange'))
    hidden.mockRestore()

    expect(localStorage.getItem('coresuite.company.last')).toBe('tenant-b')
  })
})
