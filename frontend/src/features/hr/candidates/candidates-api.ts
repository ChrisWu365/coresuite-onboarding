import { api } from '@/api/client'
import { CandidateApiError } from '@/api/candidate-api-error'
import { candidatesQueryKey } from '@/api/query-keys'
import type { components, paths } from '@/api/schema'

export type Candidate = components['schemas']['CandidateSummary']
export type CandidateStatus = components['schemas']['CandidateStatus']
export type CandidateInput = components['schemas']['CreateCandidateRequest']
export type CandidateLink = components['schemas']['CandidateLinkResponse']
/** The new link of a correction or a request for changes; `submissionUrl` is null for a member who may not see it (AC-31.23). */
export type IssuedLink = components['schemas']['IssuedCandidateLink']
export type CorrectInvitationBody = components['schemas']['CorrectInvitationRequest']

/** Draft candidates are never listed, so it has no filter pill. */
type FilterableStatus = Exclude<CandidateStatus, 'Draft'>

// A Record keyed by FilterableStatus: a status added to the backend enum is a type error until it is listed here.
const filterableStatuses: Record<FilterableStatus, true> = {
  Invited: true,
  DetailsSubmitted: true,
  PendingReview: true,
  ContractReady: true,
  ContractSigned: true,
  ReadyForActivation: true,
  Active: true,
  Closed: true,
}

/** Every filterable status, in workflow order: drives the filter pills. */
export const candidateStatuses = Object.keys(filterableStatuses) as readonly FilterableStatus[]

export type CandidatePage = components['schemas']['CandidatePage']
export type CandidateListQuery = NonNullable<paths['/api/admin/candidates']['get']['parameters']['query']>
export type CandidateSort = components['schemas']['CandidateSort']

export const candidateListKey = (query: CandidateListQuery) => [...candidatesQueryKey, 'list', query] as const

/** One page; the server filters, searches, counts and orders. */
export async function listCandidates(query: CandidateListQuery = {}): Promise<CandidatePage> {
  const { data, error, response } = await api.GET('/api/admin/candidates', { params: { query } })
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
export type CandidateInduction = components['schemas']['CandidateInduction']

/** AC-16.14: the signed H&S acknowledgement as a PDF (404 until the candidate has signed). */
export async function downloadHsAcknowledgement(id: string): Promise<Blob> {
  const { data, error, response } = await api.GET('/api/admin/candidates/{id}/hs-acknowledgement', {
    params: { path: { id } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export const candidateDetailKey = (id: string) => [...candidatesQueryKey, 'detail', id] as const

export async function getCandidate(id: string): Promise<CandidateDetail> {
  const { data, error, response } = await api.GET('/api/admin/candidates/{id}', { params: { path: { id } } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

export type ApproveResult = components['schemas']['ApproveResponse']
export type ApproveBody = components['schemas']['ApproveRequest']

/** Approve & Generate Contract: 409 = not in review or no active template, 502 = the PDF converter failed. */
export async function approveCandidate(id: string, body: ApproveBody): Promise<ApproveResult> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/approve', { params: { path: { id } }, body })
  if (data) return data
  // The 502 carries its message in `detail`; map it to the `status` key the dialog shows.
  if (response.status === 502 && error?.detail) throw new CandidateApiError({ errors: { status: [error.detail] } }, 502)
  throw new CandidateApiError(error, response.status)
}

export type CloseCandidateBody = components['schemas']['CloseCandidateRequest']

/** Closing records what happened; it is final (AC-46.1). */
export async function closeCandidate(id: string, body: CloseCandidateBody): Promise<CandidateDetail> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/close', { params: { path: { id } }, body })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

/** The candidate is `Invited` again and is emailed the reason with a new link (AC-46.22). */
export async function requestChanges(id: string, reason: string) {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/request-changes', { params: { path: { id } }, body: { reason } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

/** Corrects an `Invited` candidate; `link` is set when the email changed (AC-46.16). */
export async function correctInvitation(id: string, body: CorrectInvitationBody) {
  const { data, error, response } = await api.PUT('/api/admin/candidates/{id}/invitation', { params: { path: { id } }, body })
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

/** Activate worker: 200 with the employee (also when the candidate already has one); 409 = not ready, expired visa or email taken. */
export async function activateCandidate(id: string) {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/activate', { params: { path: { id } } })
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
