import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signinCallback } from '@/auth/__mocks__/userManager'
import { getAccessToken } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
})

describe('/auth/callback', () => {
  it('AC-21.11 completes the sign-in and lands on the dashboard', async () => {
    vi.mocked(signinCallback).mockResolvedValue(undefined)
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    const router = renderApp('/auth/callback?code=abc&state=xyz')

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    expect(signinCallback).toHaveBeenCalledOnce()
    expect(router.state.location.pathname).toBe('/')
  })

  it('AC-21.11 shows an error card outside the shell when the code exchange fails', async () => {
    vi.mocked(signinCallback).mockRejectedValue(new Error('No matching state found in storage'))

    const router = renderApp('/auth/callback?code=abc&state=stale')

    expect(await screen.findByText('Sign-in could not be completed')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in again' }).getAttribute('href')).toBe('/')
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
    expect(router.state.location.pathname).toBe('/auth/callback')
  })
})
