import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, userManager } from '@/auth/userManager'
import { adminUser, mockApiResponse, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockApiResponse(200, adminUser)
})

describe('/auth/callback', () => {
  it('completes the sign-in and lands on /sites', async () => {
    vi.mocked(userManager.signinCallback).mockResolvedValue(undefined)
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    const router = renderApp('/auth/callback?code=abc&state=xyz')

    expect(await screen.findByText('Site management is coming soon')).toBeTruthy()
    expect(userManager.signinCallback).toHaveBeenCalledOnce()
    expect(router.state.location.pathname).toBe('/sites')
  })

  it('shows an error card outside the shell when the code exchange fails', async () => {
    vi.mocked(userManager.signinCallback).mockRejectedValue(new Error('No matching state found in storage'))

    const router = renderApp('/auth/callback?code=abc&state=stale')

    expect(await screen.findByText('Sign-in could not be completed')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in again' }).getAttribute('href')).toBe('/')
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
    expect(router.state.location.pathname).toBe('/auth/callback')
  })
})
