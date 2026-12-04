import { api } from '@/api/client'
import { CandidateApiError } from '@/api/candidate-api-error'
import { candidatesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Candidate = components['schemas']['CandidateSummary']
export type CandidateStatus = components['schemas']['CandidateStatus']
export type CandidateInput = components['schemas']['CreateCandidateRequest']
export type CandidateLink = components['schemas']['CandidateLinkResponse']

/** Every status, in workflow order: drives the filter pills. */
export const candidateStatuses: readonly CandidateStatus[] = [
  'Draft',
  'Submitted',
  'PendingReview',
  'ChangesRequested',
  'Approved',
  'Rejected',
]

/** Newest first, as the server returns it. `status` is filtered on the server. */
export async function listCandidates(status?: CandidateStatus): Promise<Candidate[]> {
  const { data, error, response } = await api.GET('/api/admin/candidates', { params: { query: { status } } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export async function createCandidate(body: CandidateInput): Promise<CandidateLink> {
  const { data, error, response } = await api.POST('/api/admin/candidates', { body })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export type CandidateDetail = components['schemas']['CandidateDetail']
export type CandidateDocument = components['schemas']['DocumentResponse']
export type CandidateHistoryEntry = components['schemas']['CandidateHistoryEntry']

export const candidateDetailKey = (id: string) => [...candidatesQueryKey, 'detail', id] as const

export async function getCandidate(id: string): Promise<CandidateDetail> {
  const { data, error, response } = await api.GET('/api/admin/candidates/{id}', { params: { path: { id } } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

/** Start review or approve: no request body. */
export async function reviewCandidate(id: string, action: 'start-review' | 'approve'): Promise<CandidateDetail> {
  const path = `/api/admin/candidates/{id}/${action}` as const
  const { data, error, response } = await api.POST(path, { params: { path: { id } } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

/** Request changes or reject: the reason is required (the server checks at most 1000 characters). */
export async function decideCandidate(
  id: string,
  action: 'request-changes' | 'reject',
  reason: string,
): Promise<CandidateDetail> {
  const path = `/api/admin/candidates/{id}/${action}` as const
  const { data, error, response } = await api.POST(path, { params: { path: { id } }, body: { reason } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export async function regenerateLink(id: string, sendEmail: boolean): Promise<CandidateLink> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/link', {
    params: { path: { id } },
    body: { sendEmail },
  })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export async function convertCandidate(id: string) {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/convert', { params: { path: { id } } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export async function uploadDocument(id: string, documentTypeId: number, file: File): Promise<CandidateDocument> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/documents', {
    params: { path: { id } },
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('file', file, file.name)
      form.append('documentTypeId', String(documentTypeId))
      return form
    },
  })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}
