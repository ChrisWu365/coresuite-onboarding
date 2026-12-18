import { api } from '@/api/client'
import { CandidateApiError } from '@/api/candidate-api-error'
import type { components } from '@/api/schema'

type Schemas = components['schemas']
export type CandidatePersonalPart = Schemas['CandidatePersonalPart']
export type CandidatePersonalDetails = Schemas['CandidatePersonalDetailsResponse']
export type PayRatePurpose = Schemas['PayRatePurpose']
export type HealthDetail = Schemas['HealthDetail']

// Each call writes one entry in the view log and answers the full values of one card; the page never keeps them (AC-41.2).

/** One card of the candidate's personal details in full (AC-41.2). */
export async function showCandidatePersonal(id: string, part: CandidatePersonalPart): Promise<CandidatePersonalDetails> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/personal-details', { params: { path: { id } }, body: { part } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

/** The health answers in full; `null` until the candidate has answered. */
export async function showCandidateHealth(id: string): Promise<HealthDetail | null> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/health-details', { params: { path: { id } } })
  if (data) return data.health
  throw new CandidateApiError(error, response.status)
}

/** The pay rate in full: for the card (`Show`) or the approval form (`Approve`); `null` while none is set. */
export async function showCandidatePayRate(id: string, purpose: PayRatePurpose): Promise<number | null> {
  const { data, error, response } = await api.POST('/api/admin/candidates/{id}/pay-rate', { params: { path: { id } }, body: { purpose } })
  if (data) return data.payRate == null ? null : Number(data.payRate)
  throw new CandidateApiError(error, response.status)
}
