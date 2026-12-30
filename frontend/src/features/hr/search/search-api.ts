import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type SearchResponse = components['schemas']['SearchResponse']

/** Carries the status, so the shared retry rule repeats a 5xx only. Its message is never shown: the page has its own words. */
export class SearchApiError extends ApiFieldError {}

export async function searchCompany(text: string, signal: AbortSignal): Promise<SearchResponse> {
  const { data, error, response } = await api.GET('/api/admin/search', { params: { query: { search: text } }, signal })
  if (data) return data
  throw new SearchApiError(error, response.status)
}
