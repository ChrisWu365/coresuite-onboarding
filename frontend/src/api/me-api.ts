import { queryOptions } from '@tanstack/react-query'
import { api, onAccessVersion, onPermissionDenied, onTenantAccessLost, setActiveTenant, type AccessLostReason } from '@/api/client'
import type { components } from '@/api/schema'
import { MeApiError } from '@/api/me-api-error'

export const sessionRejected = 'Your session was rejected by the server.'

/** The signed-in admin. Throws a MeApiError whose message is ready to show. */
export async function getCurrentUser() {
  const { data, error, response } = await api.GET('/api/admin/me')
  if (data) return data
  // Only reached with a 401 after the API client's automatic re-sign-in has already failed once.
  if (response.status === 401) throw new MeApiError(sessionRejected, 401)
  throw new MeApiError(error?.title ?? 'Could not load the current user', response.status)
}

/**
 * One cache entry for the signed-in admin: the tenant gate and the sidebar panel share it. It never goes stale: the work
 * company is chosen once per mount of the gate, so a refetch on window focus must not unmount an open page when it fails, nor
 * switch the company under it when the list changes. It is asked again on purpose only: by the gate's
 * Retry (no data yet), by "Check again" on the blocked and no-company pages, when an admin request is refused for lost access,
 * after a change in the platform console (it may be to one of these companies), and when an answer names another access
 * version than the one held here (AC-55.25).
 */
export const meQueryOptions = queryOptions({ queryKey: ['me'], queryFn: getCurrentUser, staleTime: Infinity })

/** The tenant gate sets the work company through this module, like every other API call (feature code never imports the client). */
export { onAccessVersion, onPermissionDenied, onTenantAccessLost, setActiveTenant }
export type { AccessLostReason }

/** A company of the signed-in user, with their role and permissions there. */
export type TenantSummary = components['schemas']['MeTenant']
export type PermissionKey = components['schemas']['PermissionKey']
export type MeResponse = components['schemas']['MeResponse']
