import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type ContractTemplate = components['schemas']['ContractTemplateResponse']
export type ContractTemplateDetail = components['schemas']['ContractTemplateDetailResponse']

/** Newest change first: the server's order. */
export async function listContractTemplates(): Promise<ContractTemplate[]> {
  const { data, error, response } = await api.GET('/api/admin/contract-templates')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = template missing. */
export async function getContractTemplate(id: string): Promise<ContractTemplateDetail> {
  const { data, error, response } = await api.GET('/api/admin/contract-templates/{id}', { params: { path: { id } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field errors (`title`, `file`: bad file or merge tags), 409 = the title is taken (`title`). */
export async function createContractTemplate(title: string, file: File): Promise<ContractTemplate> {
  const { data, error, response } = await api.POST('/api/admin/contract-templates', {
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('title', title)
      form.append('file', file, file.name)
      return form
    },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field error (`file`), 404 = missing, 409 = inactive or a concurrent publish (`status`). Returns the list entry. */
export async function publishContractVersion(id: string, file: File): Promise<ContractTemplate> {
  const { data, error, response } = await api.POST('/api/admin/contract-templates/{id}/versions', {
    params: { path: { id } },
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
export async function setContractTemplateActive(id: string, isActive: boolean): Promise<ContractTemplate> {
  const { data, error, response } = await api.POST('/api/admin/contract-templates/{id}/active', {
    params: { path: { id } },
    body: { isActive },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/**
 * Merges the file with sample data and returns the PDF; nothing is stored. 400 = field error (`file`). A 502
 * (the converter is down) carries its message in `detail`: it is mapped under `status` so the form shows it.
 */
export async function previewContractTemplate(file: File): Promise<Blob> {
  const { data, error, response } = await api.POST('/api/admin/contract-templates/preview', {
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('file', file, file.name)
      return form
    },
    parseAs: 'blob',
  })
  if (data) return data
  const problem = error as { title?: string; detail?: string; errors?: Record<string, string[]> } | undefined
  if (response.status === 502 && problem?.detail) {
    throw new ApiFieldError({ title: problem.title, errors: { status: [problem.detail] } }, response.status)
  }
  throw new ApiFieldError(problem, response.status)
}
