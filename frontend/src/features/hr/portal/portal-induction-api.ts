import createClient from 'openapi-fetch'
import type { components, paths } from '@/api/schema'
import { PortalApiError } from './portal-api'

export type Induction = components['schemas']['InductionResponse']
export type InductionItem = components['schemas']['InductionItem']
export type QuizResult = components['schemas']['QuizResultResponse']
export type InductionSignBody = components['schemas']['SignInductionRequest']
export type InductionSignResult = components['schemas']['SignInductionResponse']

// Anonymous like portal-api: the link token is the only credential.
const publicApi = createClient<paths>({ baseUrl: '/' })

export const inductionQueryKey = (token: string) => ['portal', token, 'induction'] as const

/** AC-16.1 / AC-16.2: the locked versions with their quizzes (never the correct options). 403 `no_induction` outside `ContractSigned`. */
export async function getInduction(token: string): Promise<Induction> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/induction', {
    params: { path: { token } },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-16.1: one locked H&S PDF. */
export async function downloadInductionPdf(token: string, versionId: string): Promise<Blob> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/induction/{versionId}/pdf', {
    params: { path: { token, versionId } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-16.3: the server scores the answers (one option index per question). */
export async function submitQuiz(token: string, versionId: string, answers: number[]): Promise<QuizResult> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/induction/{versionId}/quiz', {
    params: { path: { token, versionId } },
    body: { answers },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-16.4: "I have read this document" for a version without a quiz. */
export async function confirmRead(token: string, versionId: string): Promise<InductionItem> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/induction/{versionId}/read', {
    params: { path: { token, versionId } },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-16.6: the declaration and signature. 400 carries field errors, 403 `no_induction` / `expired` / `closed` the block. */
export async function signInduction(token: string, body: InductionSignBody): Promise<InductionSignResult> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/induction/sign', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-16.13: the signed H&S acknowledgement as a PDF. */
export async function downloadSignedAcknowledgement(token: string): Promise<Blob> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/hs-acknowledgement/signed', {
    params: { path: { token } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}
