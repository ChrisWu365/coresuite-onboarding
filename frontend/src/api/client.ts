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

// The company the admin works in, held in memory only. The tenant gate (`routes/app/route.tsx`) sets it from GET /api/admin/me
// before any admin page renders; the public portal paths are never under /api/admin/, so they never send it.
let activeTenantId: string | null = null

export function setActiveTenant(id: string | null) {
  activeTenantId = id
}

/**
 * Why an admin request was refused for the whole company: its status is Suspended, its expiry has been reached, it is
 * leaving (AC-60.5), or the member's own membership is gone (removed, or left; AC-33.23).
 */
export type AccessLostReason = 'tenant_suspended' | 'tenant_expired' | 'tenant_leaving' | 'tenant_forbidden'

const accessLostReasons: readonly unknown[] = ['tenant_suspended', 'tenant_expired', 'tenant_leaving', 'tenant_forbidden'] satisfies AccessLostReason[]

const accessLostListeners = new Set<(reason: AccessLostReason) => void>()

/** The tenant gate listens here; returns the function that stops listening. */
export function onTenantAccessLost(listener: (reason: AccessLostReason) => void): () => void {
  accessLostListeners.add(listener)
  return () => accessLostListeners.delete(listener)
}

const permissionListeners = new Set<() => void>()

/** AC-31.21: an admin request was refused because the member's role lacks the permission. The shell listens and asks `me` again. */
export function onPermissionDenied(listener: () => void): () => void {
  permissionListeners.add(listener)
  return () => permissionListeners.delete(listener)
}

const accessVersionListeners = new Set<(version: string) => void>()

/** AC-55.25: an answer in the open company names the access version the server has now. The shell compares it with `me`. */
export function onAccessVersion(listener: (version: string) => void): () => void {
  accessVersionListeners.add(listener)
  return () => accessVersionListeners.delete(listener)
}

// Only answers to requests of the company that is open now count: one sent before a switch says nothing about it. No header
// (a public request) is no signal, and `me` is what the value is compared with. File downloads pass through here too.
function reportAccessVersion(request: Request, response: Response) {
  const version = response.headers.get('X-Access-Version')
  if (!version || !activeTenantId || request.headers.get('X-Tenant-Id') !== activeTenantId) return
  if (new URL(request.url).pathname === '/api/admin/me') return
  for (const listener of accessVersionListeners) listener(version)
}

// A 403 on an admin request (not /me itself, which would loop) says in `reason` why: the company lost access, or the role lacks
// the permission. Reads a clone, so the caller still reads the body it expects.
async function reportRefusal(request: Request, response: Response) {
  if (response.status !== 403) return
  const path = new URL(request.url).pathname
  if (!path.startsWith('/api/admin/') || path === '/api/admin/me') return
  let reason: unknown
  try {
    reason = ((await response.clone().json()) as { reason?: unknown } | null)?.reason
  } catch {
    return
  }
  if (accessLostReasons.includes(reason)) for (const listener of accessLostListeners) listener(reason as AccessLostReason)
  else if (reason === 'permission_denied') for (const listener of permissionListeners) listener()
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
  async onResponse({ request, response }) {
    reportAccessVersion(request, response)
    await reportRefusal(request, response)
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
