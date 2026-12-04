import { api } from '@/api/client'
import { sitesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'
import { SiteApiError } from '@/api/site-api-error'

export type Site = components['schemas']['SiteResponse']

/** The one key of a site list query (active only, or including inactive). */
export const siteListKey = (includeInactive: boolean) => [...sitesQueryKey, includeInactive] as const

export async function listSites(includeInactive: boolean): Promise<Site[]> {
  const { data, error, response } = await api.GET('/api/admin/sites', { params: { query: { includeInactive } } })
  if (data) return data
  throw new SiteApiError(error, response.status)
}
