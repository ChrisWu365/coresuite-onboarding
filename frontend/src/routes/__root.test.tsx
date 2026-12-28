import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signinCallback } from '@/auth/__mocks__/userManager'
import { getAccessToken, signIn } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
})

/** Like the real signIn: never settles, because the browser is leaving the page. */
function signedOut() {
  vi.mocked(getAccessToken).mockResolvedValue(null)
  vi.mocked(signIn).mockReturnValue(new Promise(() => {}))
}

describe('the guard of each area', () => {
  it.each([
    '/app',
    '/app/sites',
    '/app/candidates?status=PendingReview',
    '/app/employees/e-1#history',
    '/platform',
    '/platform/t-kauri',
  ])('AC-45.16 sends a visitor of %s to sign in with that address and renders nothing of the app', async (address) => {
    signedOut()

    renderApp(address)

    await waitFor(() => expect(signIn).toHaveBeenCalledExactlyOnceWith(address))
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(screen.queryByRole('heading')).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
  })

  it('lets a signed-in user through to the page inside the shell', async () => {
    vi.mocked(getAccessToken).mockResolvedValue('token-123')

    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
    expect(screen.getByRole('complementary')).toBeTruthy()
    expect(signIn).not.toHaveBeenCalled()
  })

  it('does not guard the callback path, where the sign-in is still being completed', async () => {
    signedOut()
    vi.mocked(signinCallback).mockRejectedValue(new Error('No matching state found in storage'))

    renderApp('/auth/callback')

    await waitFor(() => expect(signinCallback).toHaveBeenCalled())
    expect(getAccessToken).not.toHaveBeenCalled()
    expect(signIn).not.toHaveBeenCalled()
  })

  it.each(['/no/such/page', '/onboard', '/onboardx/abc', '/appx'])(
    'AC-45.6 shows the not-found page at %s without a sign-in: only the areas are guarded',
    async (address) => {
      signedOut()

      renderApp(address)

      expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
      expect(screen.queryByRole('complementary')).toBeNull()
      expect(signIn).not.toHaveBeenCalled()
      expect(fetch).not.toHaveBeenCalled()
    },
  )
})
