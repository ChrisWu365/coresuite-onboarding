import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import type { components } from '@/api/schema'

export type ImportPreview = components['schemas']['EmployeeImportPreview']
export type ImportRow = components['schemas']['EmployeeImportRow']
export type ImportColumn = components['schemas']['ImportColumn']
export type ImportResult = components['schemas']['EmployeeImportResult']

/**
 * The chosen file, read into memory once. The preview and the import send these same bytes: a file saved again in the
 * spreadsheet program would otherwise make the browser fail the second upload.
 */
export type ChosenFile = Readonly<{ name: string; bytes: ArrayBuffer }>

export const maxImportBytes = 2 * 1024 * 1024

function multipart(file: ChosenFile, previewHash?: string) {
  const form = new FormData()
  form.append('file', new File([file.bytes], file.name), file.name)
  if (previewHash !== undefined) form.append('previewHash', previewHash)
  return form
}

export async function previewImport(file: ChosenFile): Promise<ImportPreview> {
  const { data, error, response } = await api.POST('/api/admin/employees/import/preview', {
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => multipart(file),
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

/** 409 = the result would differ from the preview; 503 (not in the schema) = busy, nothing was saved. */
export async function runImport(file: ChosenFile, previewHash: string): Promise<ImportResult> {
  const { data, error, response } = await api.POST('/api/admin/employees/import', { body: {}, bodySerializer: () => multipart(file, previewHash) })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
