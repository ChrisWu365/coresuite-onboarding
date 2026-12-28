import { api } from '@/api/client'
import { SiteApiError } from '@/api/site-api-error'
import type { Site } from '@/api/sites-list-api'
import type { components } from '@/api/schema'

export type SiteInput = components['schemas']['CreateSiteRequest']

/** Creates a site, or updates the one with the given id. */
export async function saveSite(id: string | undefined, body: SiteInput): Promise<Site> {
  const { data, error, response } = id
    ? await api.PUT('/api/admin/sites/{id}', { params: { path: { id } }, body })
    : await api.POST('/api/admin/sites', { body })
  if (data) return data
  throw new SiteApiError(error, response.status)
}

/** Without `endActiveAssignments`, deactivating a site that has active assignments is refused with a 409. */
export async function setSiteActive(id: string, isActive: boolean, endActiveAssignments = false, expectedAssignmentCount?: number): Promise<Site> {
  const { data, error, response } = await api.PUT('/api/admin/sites/{id}/active', {
    params: { path: { id } },
    body: { isActive, endActiveAssignments, expectedAssignmentCount },
  })
  if (data) return data
  throw new SiteApiError(error, response.status)
}
