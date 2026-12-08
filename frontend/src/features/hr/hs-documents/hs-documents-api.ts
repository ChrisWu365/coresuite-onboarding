import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'
import type { QuizQuestion } from './hs-quiz-rules'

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

type NewHsDocument = Readonly<{
  title: string
  description: string
  isMandatory: boolean
  file: File
  /** `null` = no quiz (the field is left out). */
  quiz: readonly QuizQuestion[] | null
}>

/** The 502 (the Word converter failed) carries its message in `detail`; map it to the `status` key the dialogs show. */
const converterMessage = 'The Word converter is unavailable right now. Try again later, or upload a PDF.'
function uploadError(error: ConstructorParameters<typeof ApiFieldError>[0], status: number) {
  return status === 502 ? new ApiFieldError({ errors: { status: [converterMessage] } }, 502) : new ApiFieldError(error, status)
}

/** 400 = field errors (`title`, `description`, `isMandatory`, `file`, `quiz`), 502 = the Word converter failed. */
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
      if (input.quiz) form.append('quiz', JSON.stringify(input.quiz))
      return form
    },
  })
  if (data) return data
  throw uploadError(error, response.status)
}

/**
 * 400 = field errors (`file`, `quiz`), 404 = missing, 409 = inactive or a concurrent publish, 502 = the Word converter failed.
 * Returns the list entry, not the detail.
 */
export async function publishHsVersion(id: string, file: File, quiz: readonly QuizQuestion[] | null): Promise<HsDocument> {
  const { data, error, response } = await api.POST('/api/admin/hs-documents/{id}/versions', {
    params: { path: { id } },
    // The generated type only describes the form field; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('file', file, file.name)
      if (quiz) form.append('quiz', JSON.stringify(quiz))
      return form
    },
  })
  if (data) return data
  throw uploadError(error, response.status)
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

export type EmployeeHsAcknowledgement = components['schemas']['EmployeeHsAcknowledgementResponse']
export type AssignmentResult = components['schemas']['AssignHsDocumentResponse']

/** One employee's H&S acknowledgements (the employee page lists them; assigning a document changes them). */
export const employeeHsAcknowledgementsPrefix = [...employeesQueryKey, 'hs-acknowledgements'] as const
export const employeeHsAcknowledgementsKey = (employeeId: string) => [...employeeHsAcknowledgementsPrefix, employeeId] as const

/** Every row of the employee, all versions: the server's order (title, then newest version). 404 = employee missing. */
export async function listEmployeeHsAcknowledgements(employeeId: string): Promise<EmployeeHsAcknowledgement[]> {
  const { data, error, response } = await api.GET('/api/admin/employees/{employeeId}/hs-acknowledgements', {
    params: { path: { employeeId } },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/**
 * Assigns the current version to the listed employees, or to every eligible one (`'all'`). 400 = field errors
 * (`employeeIds`), 404 = document missing, 409 = inactive, an ineligible employee or a concurrent change.
 */
export async function assignHsDocument(id: string, target: readonly string[] | 'all'): Promise<AssignmentResult> {
  const { data, error, response } = await api.POST('/api/admin/hs-documents/{id}/assignments', {
    params: { path: { id } },
    body: target === 'all' ? { all: true, employeeIds: null } : { all: null, employeeIds: [...target] },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

export type HsLink = components['schemas']['HsLinkResponse']

/** Issues a new link now and returns it once; the employee's previous link stops working. 404 = employee missing, 409 = not eligible. */
export async function regenerateHsLink(employeeId: string): Promise<HsLink> {
  const { data, error, response } = await api.POST('/api/admin/employees/{employeeId}/hs-link', {
    params: { path: { employeeId } },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** Queues a link email (202). 404 = employee missing, 409 = not eligible. */
export async function emailHsLink(employeeId: string): Promise<void> {
  const { data, error, response } = await api.POST('/api/admin/employees/{employeeId}/hs-link/email', {
    params: { path: { employeeId } },
  })
  if (data) return
  throw new ApiFieldError(error, response.status)
}
