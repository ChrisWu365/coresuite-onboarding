import { queryOptions } from '@tanstack/react-query'
import { api, setActiveTenant } from '@/api/client'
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
 * company is chosen once per page load, so a refetch on window focus must not unmount an open page when it fails, nor
 * switch the company under it when the list changes. Only the gate's Retry (shown when there is no data) asks again.
 */
export const meQueryOptions = queryOptions({ queryKey: ['me'], queryFn: getCurrentUser, staleTime: Infinity })

/** The tenant gate sets the work company through this module, like every other API call (feature code never imports the client). */
export { setActiveTenant }
