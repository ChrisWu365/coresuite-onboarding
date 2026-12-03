import { api } from '@/api/client'
import { ApiFieldError } from '@/api/api-field-error'
import type { components } from '@/api/schema'
import { sitesQueryKey, type Site } from './sites-api'

export type SiteAssignment = components['schemas']['SiteAssignmentResponse']

/** A failed single-site call. `status` tells a missing site (404) from other failures. */
export class SiteDetailError extends ApiFieldError {
  readonly status: number | undefined

  constructor(problem: ConstructorParameters<typeof ApiFieldError>[0], status?: number) {
    super(problem)
    this.name = 'SiteDetailError'
    this.status = status
  }
}

// Under `['sites']`, so saving or (de)activating a site refreshes the page without extra wiring.
export const siteDetailKey = (id: string) => [...sitesQueryKey, 'detail', id] as const

export async function getSite(id: string): Promise<Site> {
  const { data, error, response } = await api.GET('/api/admin/sites/{id}', { params: { path: { id } } })
  if (data) return data
  throw new SiteDetailError(error, response.status)
}

/** Active first, then ended, newest start first: the server's order. */
export async function listSiteAssignments(id: string): Promise<SiteAssignment[]> {
  const { data, error, response } = await api.GET('/api/admin/sites/{id}/assignments', { params: { path: { id } } })
  if (data) return data
  throw new SiteDetailError(error, response.status)
}
