import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signinCallback } from '@/auth/__mocks__/userManager'
import { getAccessToken } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
})

describe('/auth/callback', () => {
  it('AC-45.16 completes the sign-in and lands on /app when no page was asked for', async () => {
    vi.mocked(signinCallback).mockResolvedValue(undefined)
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    const router = renderApp('/auth/callback?code=abc&state=xyz')

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    expect(signinCallback).toHaveBeenCalledOnce()
    expect(router.state.location.pathname).toBe('/app')
  })

  it('AC-45.16 opens the page that was asked for, with its filters', async () => {
    vi.mocked(signinCallback).mockResolvedValue({ state: '/app/candidates?status=PendingReview' })
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    const router = renderApp('/auth/callback?code=abc&state=xyz')

    await waitFor(() => expect(router.state.location.href).toBe('/app/candidates?status=PendingReview'))
    expect(await screen.findByRole('heading', { name: 'Candidates' })).toBeTruthy()
  })

  it.each(['https://evil.test', '//evil.test', '/onboard/x', '/auth/callback'])('AC-45.17 ignores the return address %s and opens /app', async (state) => {
    vi.mocked(signinCallback).mockResolvedValue({ state })
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    const router = renderApp('/auth/callback?code=abc&state=xyz')

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    expect(router.state.location.href).toBe('/app')
  })

  it('AC-21.11 shows an error card outside the shell when the code exchange fails', async () => {
    vi.mocked(signinCallback).mockRejectedValue(new Error('No matching state found in storage'))

    const router = renderApp('/auth/callback?code=abc&state=stale')

    expect(await screen.findByText('Sign-in could not be completed')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in again' }).getAttribute('href')).toBe('/app')
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
    expect(router.state.location.pathname).toBe('/auth/callback')
  })
})
