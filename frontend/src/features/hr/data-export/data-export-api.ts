import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type DataExport = components['schemas']['DataExportResponse']

export const dataExportsQueryKey = ['data-exports'] as const

/** The newest 50 exports of the company, newest first. */
export async function listDataExports(): Promise<DataExport[]> {
  const { data, error, response } = await api.GET('/api/admin/data-exports')
  if (data) return data.exports
  throw new ApiFieldError(error, response.status)
}

/** `code` is the current one of the authenticator app. The answer also sets the one-time cookie for the download. */
export async function createDataExport(code: string): Promise<DataExport> {
  const { data, error, response } = await api.POST('/api/admin/data-exports', { body: { code } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/**
 * AC-51.3: an ordinary browser download, never `fetch` and a blob (the file can be larger than the memory of the tab). The
 * cookie of the export travels with it; the address carries no secret.
 */
export function startDownload(id: string) {
  const link = document.createElement('a')
  link.href = `/api/data-exports/${id}/file`
  // Empty: the server names the file.
  link.download = ''
  document.body.append(link)
  link.click()
  link.remove()
}

/** Not ended yet: the list is asked again until it is. */
export const isActive = (entry: DataExport) => entry.status === 'Prepared' || entry.status === 'Running'

export function filesText(count: number) {
  return `${count.toLocaleString('en-NZ')} ${count === 1 ? 'file' : 'files'}`
}
