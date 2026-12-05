import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type HsDocument = components['schemas']['HsDocumentResponse']
export type HsDocumentDetail = components['schemas']['HsDocumentDetailResponse']

/** Newest first: the server's order. */
export async function listHsDocuments(): Promise<HsDocument[]> {
  const { data, error, response } = await api.GET('/api/admin/hs-documents')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = document missing. */
export async function getHsDocument(id: string): Promise<HsDocumentDetail> {
  const { data, error, response } = await api.GET('/api/admin/hs-documents/{id}', { params: { path: { id } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

type NewHsDocument = Readonly<{ title: string; description: string; isMandatory: boolean; file: File }>

/** 400 = field errors (`title`, `description`, `isMandatory`, `file`). */
export async function uploadHsDocument(input: NewHsDocument): Promise<HsDocument> {
  const { data, error, response } = await api.POST('/api/admin/hs-documents', {
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('title', input.title)
      if (input.description) form.append('description', input.description)
      form.append('isMandatory', String(input.isMandatory))
      form.append('file', input.file, input.file.name)
      return form
    },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field error (`file`), 404 = missing, 409 = inactive or a concurrent publish. Returns the list entry, not the detail. */
export async function publishHsVersion(id: string, file: File): Promise<HsDocument> {
  const { data, error, response } = await api.POST('/api/admin/hs-documents/{id}/versions', {
    params: { path: { id } },
    // The generated type only describes the form field; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('file', file, file.name)
      return form
    },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = missing. */
export async function setHsDocumentActive(id: string, isActive: boolean): Promise<HsDocument> {
  const { data, error, response } = await api.POST('/api/admin/hs-documents/{id}/active', {
    params: { path: { id } },
    body: { isActive },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
