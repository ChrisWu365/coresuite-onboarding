import { api } from '@/api/client'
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
