import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, signIn } from '@/auth/userManager'
import { portalForm, servePortal, token } from '@/test/portal'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const address = (router: ReturnType<typeof renderApp>) => router.state.location.href

describe('the start page', () => {
  it('AC-45.18 opens /app', async () => {
    const router = renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    expect(address(router)).toBe('/app')
  })

  it('AC-45.18 keeps the company the invitation page asked for', async () => {
    const router = renderApp('/?company=t-beta')

    await waitFor(() => expect(address(router)).toBe('/app?company=t-beta'))
  })

  it('AC-45.18 carries the company through a sign-in', async () => {
    vi.mocked(getAccessToken).mockResolvedValue(null)
    vi.mocked(signIn).mockReturnValue(new Promise(() => {}))

    renderApp('/?company=t-beta')

    await waitFor(() => expect(signIn).toHaveBeenCalledExactlyOnceWith('/app?company=t-beta'))
  })
})

describe('the old admin addresses', () => {
  it.each([
    ['/sites', '/app/sites'],
    ['/candidates?status=PendingReview', '/app/candidates?status=PendingReview'],
    ['/employees/e-1#history', '/app/employees/e-1#history'],
    ['/employees?status=Active&site=none', '/app/employees?status=Active&site=none'],
    ['/email-outbox?status=Failed', '/app/email-outbox?status=Failed'],
    ['/contracts/c-1', '/app/contracts/c-1'],
    ['/hs-documents', '/app/hs-documents'],
    ['/email-templates/Invitation', '/app/email-templates/Invitation'],
    ['/members', '/app/members'],
    ['/Employees/E-1', '/app/Employees/E-1'],
    ['/MEMBERS', '/app/MEMBERS'],
  ])('AC-45.19 sends %s to %s', async (old, now) => {
    const router = renderApp(old)

    await waitFor(() => expect(address(router)).toBe(now))
    expect(screen.queryByRole('heading', { name: 'Page not found' })).toBeNull()
  })

  it.each(['/employeesx', '/candidate/1', '/settings'])('AC-45.19 shows the not-found page for %s', async (unknown) => {
    const router = renderApp(unknown)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
    expect(address(router)).toBe(unknown)
  })
})

describe('the old candidate link', () => {
  it('AC-45.20 opens /onboard/<token> with query and fragment, without a sign-in', async () => {
    vi.mocked(getAccessToken).mockResolvedValue(null)
    servePortal({ get: () => ({ status: 200, body: portalForm }) })

    const router = renderApp(`/apply/${token}?source=email#top`)

    expect(await screen.findByRole('heading', { name: 'Complete your details' })).toBeTruthy()
    expect(address(router)).toBe(`/onboard/${token}?source=email#top`)
    expect(getAccessToken).not.toHaveBeenCalled()
    expect(signIn).not.toHaveBeenCalled()
  })
})
