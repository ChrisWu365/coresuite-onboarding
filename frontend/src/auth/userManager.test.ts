import { describe, expect, it, vi } from 'vitest'
import { onPageEnding } from '@/lib/page-ending'
import { callbackPath, getAccessToken, signIn, signOut } from './userManager'

const oidc = vi.hoisted(() => {
  const settings: Record<string, unknown> = {}
  return {
    settings,
    getUser: vi.fn(),
    signinSilent: vi.fn(),
    signinRedirect: vi.fn(),
    signoutRedirect: vi.fn(),
  }
})

vi.mock('oidc-client-ts', () => ({
  UserManager: class {
    getUser = oidc.getUser
    signinSilent = oidc.signinSilent
    signinRedirect = oidc.signinRedirect
    signoutRedirect = oidc.signoutRedirect
    constructor(settings: Record<string, unknown>) {
      oidc.settings = settings
    }
  },
}))

const origin = window.location.origin

describe('UserManager settings', () => {
  it('uses the page origin as authority with the code flow and refresh tokens', () => {
    expect(oidc.settings).toMatchObject({
      authority: origin,
      client_id: 'coresuite-spa',
      response_type: 'code',
      scope: 'openid profile offline_access',
      redirect_uri: `${origin}/auth/callback`,
      automaticSilentRenew: true,
    })
    expect(callbackPath).toBe('/auth/callback')
  })

  it('returns to the origin with a trailing slash after sign-out, as seeded on the server', () => {
    expect(oidc.settings.post_logout_redirect_uri).toBe(origin + '/')
  })
})

describe('getAccessToken', () => {
  it('returns the stored access token of a valid user', async () => {
    oidc.getUser.mockResolvedValue({ expired: false, access_token: 'valid' })

    expect(await getAccessToken()).toBe('valid')
    expect(oidc.signinSilent).not.toHaveBeenCalled()
  })

  it('returns null when nobody is signed in', async () => {
    oidc.getUser.mockResolvedValue(null)

    expect(await getAccessToken()).toBeNull()
    expect(oidc.signinSilent).not.toHaveBeenCalled()
  })

  it('renews silently when the user is expired but has a refresh token', async () => {
    oidc.getUser.mockResolvedValue({ expired: true, refresh_token: 'r', access_token: 'old' })
    oidc.signinSilent.mockResolvedValue({ expired: false, access_token: 'renewed' })

    expect(await getAccessToken()).toBe('renewed')
  })

  it('returns null when the silent renewal fails', async () => {
    oidc.getUser.mockResolvedValue({ expired: true, refresh_token: 'r', access_token: 'old' })
    oidc.signinSilent.mockRejectedValue(new Error('invalid_grant'))

    expect(await getAccessToken()).toBeNull()
  })

  it('returns null for an expired user without a refresh token, without trying to renew', async () => {
    oidc.getUser.mockResolvedValue({ expired: true, access_token: 'old' })

    expect(await getAccessToken()).toBeNull()
    expect(oidc.signinSilent).not.toHaveBeenCalled()
  })
})

describe('signIn', () => {
  it('redirects to the login page and never settles, because the page is navigating away', async () => {
    oidc.signinRedirect.mockResolvedValue(undefined)

    const outcome = await Promise.race([
      signIn().then(() => 'settled'),
      new Promise((resolve) => setTimeout(() => resolve('pending'), 20)),
    ])

    expect(oidc.signinRedirect).toHaveBeenCalledOnce()
    expect(outcome).toBe('pending')
  })

  it('AC-45.16 sends the requested address with the sign-in, or the address of the page it is on', () => {
    oidc.signinRedirect.mockResolvedValue(undefined)
    window.history.replaceState(null, '', '/app/sites?x=1')

    void signIn('/app/employees/e-1')
    void signIn()

    expect(oidc.signinRedirect).toHaveBeenNthCalledWith(1, { state: '/app/employees/e-1' })
    expect(oidc.signinRedirect).toHaveBeenNthCalledWith(2, { state: '/app/sites?x=1' })
    window.history.replaceState(null, '', '/')
  })
})

describe('signOut', () => {
  it('redirects to the end-session endpoint', async () => {
    oidc.signoutRedirect.mockResolvedValue(undefined)

    await signOut()

    expect(oidc.signoutRedirect).toHaveBeenCalledOnce()
  })
})

describe('AC-48.20 announcing that the page ends', () => {
  const redirects = [
    ['signIn', () => signIn('/app'), oidc.signinRedirect],
    ['signOut', () => signOut(), oidc.signoutRedirect],
  ] as const

  it.each(redirects)('AC-48.20 %s announces before the redirect, and arms the guard again when it is rejected', async (_name, start, redirect) => {
    const failed = vi.fn()
    const ending = vi.fn(() => failed)
    const off = onPageEnding(ending)
    redirect.mockRejectedValueOnce(new Error('offline'))

    await expect(start()).rejects.toThrow('offline')

    expect(ending).toHaveBeenCalledOnce()
    expect(failed).toHaveBeenCalledOnce()
    off()
  })
})
