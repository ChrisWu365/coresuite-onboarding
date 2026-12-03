import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signinCallback } from '@/auth/__mocks__/userManager'
import { getAccessToken, signIn } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
})

describe('root auth guard', () => {
  it('sends an unauthenticated visitor to sign in and renders nothing of the app', async () => {
    vi.mocked(getAccessToken).mockResolvedValue(null)
    // Like the real signIn: never settles, because the browser is leaving the page.
    vi.mocked(signIn).mockReturnValue(new Promise(() => {}))

    renderApp('/sites')

    await waitFor(() => expect(signIn).toHaveBeenCalledOnce())
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(screen.queryByRole('heading', { name: 'Sites' })).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
  })

  it('lets a signed-in user through to the page inside the shell', async () => {
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    renderApp('/sites')

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
    expect(screen.getByRole('complementary')).toBeTruthy()
    expect(signIn).not.toHaveBeenCalled()
  })

  it('does not guard the callback path, where the sign-in is still being completed', async () => {
    vi.mocked(getAccessToken).mockResolvedValue(null)
    vi.mocked(signinCallback).mockRejectedValue(new Error('No matching state found in storage'))

    renderApp('/auth/callback')

    await waitFor(() => expect(signinCallback).toHaveBeenCalled())
    expect(getAccessToken).not.toHaveBeenCalled()
    expect(signIn).not.toHaveBeenCalled()
  })
})
