import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type HsDocument = components['schemas']['HsDocumentResponse']

/** Newest first: the server's order. */
export async function listHsDocuments(): Promise<HsDocument[]> {
  const { data, error, response } = await api.GET('/api/admin/hs-documents')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
