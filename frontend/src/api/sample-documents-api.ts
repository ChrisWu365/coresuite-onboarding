import { api } from '@/api/client'
import { DocumentApiError } from '@/api/document-api-error'

export type SampleKind = 'contract-template' | 'hs-document' | 'employee-import'

const get = {
  'contract-template': () => api.GET('/api/admin/contract-templates/sample', { parseAs: 'blob' }),
  'hs-document': () => api.GET('/api/admin/hs-documents/sample', { parseAs: 'blob' }),
  'employee-import': () => api.GET('/api/admin/employees/import/template', { parseAs: 'blob' }),
}

/** Downloads a starter file (`.docx`, or the import's `.xlsx`); admin-only, so it goes through the authenticated client. */
export async function downloadSample(kind: SampleKind): Promise<Blob> {
  const { data, error, response } = await get[kind]()
  if (data) return data
  throw new DocumentApiError(error, response.status)
}
