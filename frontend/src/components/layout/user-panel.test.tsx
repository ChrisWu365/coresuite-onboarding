import { QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createQueryClient } from '@/api/query-retry'
import { removeUser } from '@/auth/__mocks__/userManager'
import { getAccessToken, signIn, signOut } from '@/auth/userManager'
import { openAccountMenu } from '@/test/company-access'
import { adminUser, mockApiResponse } from '@/test/render-app'
import { inRole } from '@/test/roles'
import { TenantContext } from './tenant-context'
import { UserPanel } from './user-panel'

vi.mock('@/auth/userManager')

// The app's retry policy, without the back-off delay.
function renderPanel(collapsed = false, role = 'Owner') {
  const active = { ...adminUser.tenants[0]!, ...inRole(), role }
  const client = createQueryClient()
  client.setDefaultOptions({ queries: { ...client.getDefaultOptions().queries, retryDelay: 0 } })
  render(
    <QueryClientProvider client={client}>
      <TenantContext.Provider value={{ tenants: [active], active }}>
        <UserPanel collapsed={collapsed} />
      </TenantContext.Provider>
    </QueryClientProvider>,
  )
}

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  vi.mocked(signOut).mockResolvedValue()
})

describe('UserPanel', () => {
  it('AC-31.16 shows a loading state, then the email and the role in the open company', async () => {
    mockApiResponse(200, adminUser)
    renderPanel(false, 'Member')

    expect(screen.getByText('Loading…')).toBeTruthy()
    expect(await screen.findByText('admin@example.com')).toBeTruthy()
    expect(screen.getByText('Member')).toBeTruthy()
    expect(screen.queryByText('Loading…')).toBeNull()
  })

  it('shows the ProblemDetails title on a 403, without a sign-in link', async () => {
    mockApiResponse(403, { title: 'Forbidden', status: 403 })
    renderPanel()

    expect(await screen.findByText('Forbidden')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Sign in again' })).toBeNull()
  })

  it('falls back to a generic message when the error has no title', async () => {
    mockApiResponse(500, {})
    renderPanel()

    expect(await screen.findByText('Could not load the current user')).toBeTruthy()
  })

  it('shows the rejected-session message and a "Sign in again" link when a fresh token gets a 401', async () => {
    // The API client already redirected once for a 401, so this one must surface instead of looping.
    sessionStorage.setItem('coresuite.auth.redirected-after-401', '1')
    mockApiResponse(401)
    window.history.replaceState(null, '', '/app/sites?x=1')
    renderPanel()

    expect(await screen.findByText('Your session was rejected by the server.')).toBeTruthy()
    const link = screen.getByRole('link', { name: 'Sign in again' })
    expect(link.getAttribute('href')).toBe('/app/sites?x=1')
    expect(signIn).not.toHaveBeenCalled()
    expect(removeUser).toHaveBeenCalledOnce()
  })

  it.each<[number, string]>([
    [401, 'Your session was rejected by the server.'],
    [403, 'Rejected'],
  ])('AC-01.31 sends one request for a %i, without retrying', async (status, message) => {
    mockApiResponse(status, { title: 'Rejected', status })
    renderPanel()

    await screen.findByText(message)
    expect(vi.mocked(fetch)).toHaveBeenCalledTimes(1)
  })

  it('AC-21.12 keeps the rejected-session error and the "Sign in again" link on the collapsed rail', async () => {
    sessionStorage.setItem('coresuite.auth.redirected-after-401', '1')
    mockApiResponse(401)
    window.history.replaceState(null, '', '/app/members')
    renderPanel(true)

    expect(await screen.findByRole('img', { name: 'Your session was rejected by the server.' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in again' }).getAttribute('href')).toBe('/app/members')
    expect(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' })).toBeTruthy()
  })

  it('AC-21.12 shows only the error icon, without a sign-in link, for a 403 on the collapsed rail', async () => {
    mockApiResponse(403, { title: 'Forbidden', status: 403 })
    renderPanel(true)

    expect(await screen.findByRole('img', { name: 'Forbidden' })).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Sign in again' })).toBeNull()
  })

  it.each([false, true])('AC-32.6 links to the server-rendered account security page as a plain link (collapsed: %s)', async (collapsed) => {
    mockApiResponse(200, adminUser)
    renderPanel(collapsed)

    const link = within(await openAccountMenu()).getByRole('menuitem', { name: 'Account security' })
    expect(link.tagName).toBe('A')
    expect(link.getAttribute('href')).toBe('/account/security')
  })

  it('signs out when "Sign out" is chosen', async () => {
    mockApiResponse(200, adminUser)
    renderPanel()
    await screen.findByText('admin@example.com')

    fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' }))

    expect(signOut).toHaveBeenCalledOnce()
  })

  it('AC-45.13 keeps "Sign out" reachable when `me` cannot be loaded', async () => {
    mockApiResponse(500, {})
    renderPanel()
    await screen.findByText('Could not load the current user')

    fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' }))

    expect(signOut).toHaveBeenCalledOnce()
  })
})
