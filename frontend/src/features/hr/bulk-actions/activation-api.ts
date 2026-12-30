import { CandidateApiError } from '@/api/candidate-api-error'
import { api } from '@/api/client'
import type { components, paths } from '@/api/schema'

export type ActivationResult = components['schemas']['BulkActivationResult']
export type ActivationPerson = components['schemas']['BulkActivationPerson']
export type ActivationOutcome = components['schemas']['ActivationOutcome']
export type ReadyListQuery = NonNullable<paths['/api/admin/candidates/ready-ids']['get']['parameters']['query']>

/** The ready people among those the list matches, on all its pages (the first 500). The page number is not sent. */
export async function listReadyIds(list: ReadyListQuery & Readonly<{ page?: unknown }>) {
  const query = { ...list }
  delete query.page
  const { data, error, response } = await api.GET('/api/admin/candidates/ready-ids', { params: { query } })
  if (data) return data
  throw new CandidateApiError(error, response.status)
}

async function send(candidateIds: readonly string[], validateOnly: boolean, signal: AbortSignal): Promise<ActivationResult> {
  const body = { candidateIds: [...candidateIds], validateOnly }
  const { data, error, response } = await api.POST('/api/admin/candidates/bulk/activate', { body, signal })
  if (data) return data
  // A proxy answers with a page of its own, not with a problem: only the status says something then.
  throw new CandidateApiError(typeof error === 'object' ? error : undefined, response.status)
}

/** Says what would happen; nothing is saved. */
export const checkActivation = (ids: readonly string[], signal: AbortSignal) => send(ids, true, signal)

export const activatePart = (ids: readonly string[], signal: AbortSignal) => send(ids, false, signal)
