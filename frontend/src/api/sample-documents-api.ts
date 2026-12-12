import { api } from '@/api/client'
import { DocumentApiError } from '@/api/document-api-error'

export type SampleKind = 'contract-template' | 'hs-document'

/** Downloads the starter `.docx` for a template kind; admin-only, so it goes through the authenticated client. */
export async function downloadSample(kind: SampleKind): Promise<Blob> {
  const { data, error, response } =
    kind === 'contract-template'
      ? await api.GET('/api/admin/contract-templates/sample', { parseAs: 'blob' })
      : await api.GET('/api/admin/hs-documents/sample', { parseAs: 'blob' })
  if (data) return data
  throw new DocumentApiError(error, response.status)
}
