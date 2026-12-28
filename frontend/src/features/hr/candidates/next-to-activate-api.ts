import { api } from '@/api/client'
import { CandidateApiError } from '@/api/candidate-api-error'
import type { components } from '@/api/schema'

export type NextToActivate = components['schemas']['NextToActivateResponse']

export async function getNextToActivate(): Promise<NextToActivate> {
  const { data, error, response } = await api.GET('/api/admin/candidates/next-to-activate')
  if (data) return data
  throw new CandidateApiError(error, response.status)
}
