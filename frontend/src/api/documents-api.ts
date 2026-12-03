import { api } from '@/api/client'
import { CandidateApiError } from '@/api/candidate-api-error'

/** Downloads through the authenticated API client (a plain link could not send the bearer token). */
export async function downloadDocument(id: string): Promise<Blob> {
  const { data, error } = await api.GET('/api/admin/documents/{id}/content', {
    params: { path: { id } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new CandidateApiError(error)
}
