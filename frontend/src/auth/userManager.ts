import { UserManager } from 'oidc-client-ts'
import { pageEnding } from '@/lib/page-ending'
import { currentAddress } from './return-address'

// The backend is the identity provider and shares the SPA's origin in every environment
// (Caddy in production, the Vite proxy in dev), so the authority is simply the current origin.
const origin = window.location.origin

export const callbackPath = '/auth/callback'

export const userManager = new UserManager({
  authority: origin,
  client_id: 'coresuite-spa',
  response_type: 'code', // oidc-client-ts always adds PKCE to the code flow
  scope: 'openid profile offline_access',
  redirect_uri: origin + callbackPath,
  // The trailing slash is required: the server seeds exactly `<origin>/`.
  post_logout_redirect_uri: origin + '/',
  // With offline_access the renewal uses the refresh token, no hidden iframe.
  automaticSilentRenew: true,
})

/**
 * Returns a usable access token, or null when the user has to sign in again.
 * Access tokens are opaque (encrypted) — never decode them; user info comes from /api/admin/me.
 */
export async function getAccessToken(): Promise<string | null> {
  let user = await userManager.getUser()
  if (user?.expired && user.refresh_token) {
    // E.g. the tab slept past the access token lifetime, so the automatic renewal never ran.
    user = await userManager.signinSilent().catch(() => null)
  }
  return user && !user.expired ? user.access_token : null
}

/**
 * Sends the browser to the login page; the callback brings the user back to `returnTo` (AC-45.16). The promise never
 * resolves: the page is navigating away.
 */
export async function signIn(returnTo: string = currentAddress()): Promise<never> {
  await leave(() => userManager.signinRedirect({ state: returnTo }))
  return new Promise<never>(() => {})
}

export function signOut(): Promise<void> {
  return leave(() => userManager.signoutRedirect())
}

/** AC-48.20: the redirect ends the page, so nothing is asked about unsaved input; a failed one arms the guard again. */
async function leave(redirect: () => Promise<void>) {
  const failed = pageEnding()
  try {
    await redirect()
  } catch (error) {
    failed()
    throw error
  }
}
