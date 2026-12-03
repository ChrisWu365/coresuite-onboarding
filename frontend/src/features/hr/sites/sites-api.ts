import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type Site = components['schemas']['SiteResponse']
export type SiteInput = components['schemas']['CreateSiteRequest']

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed Sites call. `fieldErrors` carries the server's per-field messages (400 validation, 409 duplicate name). */
export class SiteApiError extends Error {
  readonly fieldErrors: Record<string, string[]>

  constructor(problem: Problem | undefined) {
    super(problem?.title ?? 'The request failed')
    this.name = 'SiteApiError'
    this.fieldErrors = (problem && 'errors' in problem && problem.errors) || {}
  }
}

export const sitesQueryKey = ['sites'] as const
/** The one key of a site list query (active only, or including inactive). */
export const siteListKey = (includeInactive: boolean) => [...sitesQueryKey, includeInactive] as const

export async function listSites(includeInactive: boolean): Promise<Site[]> {
  const { data, error } = await api.GET('/api/admin/sites', { params: { query: { includeInactive } } })
  if (data) return data
  throw new SiteApiError(error)
}

/** Creates a site, or updates the one with the given id. */
export async function saveSite(id: string | undefined, body: SiteInput): Promise<Site> {
  const { data, error } = id
    ? await api.PUT('/api/admin/sites/{id}', { params: { path: { id } }, body })
    : await api.POST('/api/admin/sites', { body })
  if (data) return data
  throw new SiteApiError(error)
}

export async function setSiteActive(id: string, isActive: boolean): Promise<Site> {
  const { data, error } = await api.PUT('/api/admin/sites/{id}/active', {
    params: { path: { id } },
    body: { isActive },
  })
  if (data) return data
  throw new SiteApiError(error)
}
