import { api } from '@/api/client'
import { MembersApiError } from '@/api/members-api-error'

/** The signed-in member leaves the open company. 409 under `errors.status` when they are its last Owner (AC-33.17). */
export async function leaveCompany(): Promise<void> {
  const { error, response } = await api.POST('/api/admin/members/leave')
  if (!response.ok) throw new MembersApiError(error, response.status)
}
