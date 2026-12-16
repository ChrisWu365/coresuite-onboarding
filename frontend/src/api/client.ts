import createClient from 'openapi-fetch'
import { getAccessToken, signIn, userManager } from '@/auth/userManager'
import type { paths } from './schema'

// Same origin in every environment: Caddy (prod) and the Vite proxy (dev) forward backend paths.
export const api = createClient<paths>({ baseUrl: '/' })

// Set just before a 401 sends the browser to sign in again. The server's login cookie makes that
// round trip silent, so without this one-shot flag a server that keeps rejecting freshly issued
// tokens would loop authorize -> callback -> API -> 401 forever.
const redirectedFlag = 'coresuite.auth.redirected-after-401'

// sessionStorage can throw (e.g. storage blocked by the browser); auth must keep working without it.
function redirectedAlready(): boolean {
  try {
    return sessionStorage.getItem(redirectedFlag) !== null
  } catch {
    return false
  }
}

function setRedirected(value: boolean) {
  try {
    if (value) sessionStorage.setItem(redirectedFlag, '1')
    else sessionStorage.removeItem(redirectedFlag)
  } catch {
    // Ignored: see redirectedAlready.
  }
}

// The company the admin works in, held in memory only. The gate in the root layout sets it from GET /api/admin/me
// before any admin page renders; the public portal paths are never under /api/admin/, so they never send it.
let activeTenantId: string | null = null

export function setActiveTenant(id: string | null) {
  activeTenantId = id
}

api.use({
  async onRequest({ request }) {
    const token = await getAccessToken()
    if (token) {
      request.headers.set('Authorization', `Bearer ${token}`)
    }
    if (activeTenantId && new URL(request.url).pathname.startsWith('/api/admin/')) {
      request.headers.set('X-Tenant-Id', activeTenantId)
    }
    return request
  },
  // Returns nothing: the response is passed through unchanged in every case.
  async onResponse({ response }) {
    if (response.status !== 401) {
      setRedirected(false)
    } else if (redirectedAlready()) {
      // A brand-new token was rejected too: stop, drop the session, and let the caller show the error.
      setRedirected(false)
      await userManager.removeUser()
    } else {
      // The token was rejected (revoked, or server keys rotated): try one fresh sign-in.
      setRedirected(true)
      await signIn()
    }
  },
})
