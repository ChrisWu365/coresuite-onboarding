import createClient from 'openapi-fetch'
import type { components, paths } from '@/api/schema'
import { CandidateApiError } from '@/api/candidate-api-error'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'

// The candidate is anonymous: this client deliberately has none of the auth middleware of
// `@/api/client` (no bearer token, and no sign-in redirect on a 401). The link token is the only credential.
const publicApi = createClient<paths>({ baseUrl: '/' })

export type PortalForm = components['schemas']['CandidateFormResponse']
export type PortalOnboarding = components['schemas']['OnboardingDetails']
export type PortalStep = components['schemas']['OnboardingStep']
export type IdentityBody = components['schemas']['SaveIdentityRequest']
export type RightToWorkBody = components['schemas']['SaveRightToWorkRequest']
export type TaxAndBankBody = components['schemas']['SaveTaxAndBankRequest']
export type HealthBody = components['schemas']['SaveHealthRequest']
export type PortalSubmitted = components['schemas']['CandidateSubmittedResponse']
export type PortalDocument = components['schemas']['DocumentResponse']
export type PortalSummary = components['schemas']['CandidateSummaryResponse']

/** Why the portal cannot be used: the server's 403 `reason`, or 404 for an unknown link. */
export type PortalBlock = 'invalid' | 'expired' | 'locked' | 'closed' | 'unavailable'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed portal call. `block` is set when the link itself is unusable (404, or 403 expired / locked / closed / unavailable). */
export class PortalApiError extends CandidateApiError {
  readonly block: PortalBlock | undefined
  /** The server's 403 `reason` (`no_agreement` has no block of its own). */
  readonly reason: string | undefined

  constructor(problem: Problem | undefined, httpStatus: number) {
    // AC-02.38: on 429 the server's detail text is not shown; the fixed message goes through the usual `status` field.
    super(httpStatus === 429 ? { errors: { status: [tooManyAttemptsMessage] } } : problem, httpStatus)
    this.name = 'PortalApiError'
    // `reason` is a ProblemDetails extension member, so it is not part of the generated type.
    const reason = (problem as { reason?: unknown } | undefined)?.reason
    if (httpStatus === 404) this.block = 'invalid'
    else if (httpStatus === 403 && (reason === 'expired' || reason === 'locked' || reason === 'closed' || reason === 'unavailable')) this.block = reason
    this.reason = typeof reason === 'string' ? reason : undefined
  }
}

export const portalQueryKey = (token: string) => ['portal', token] as const

export async function getPortalForm(token: string): Promise<PortalForm> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}', {
    params: { path: { token } },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export async function submitPortalForm(token: string): Promise<PortalSubmitted> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/submit', {
    params: { path: { token } },
  })
  if (data) return data
  // A 502 (the agreement could not be generated) carries its message in `detail`; the review step shows `status`.
  if (response.status === 502 && error?.detail) throw new PortalApiError({ errors: { status: [error.detail] } }, 502)
  throw new PortalApiError(error, response.status)
}

// One function per step: each endpoint has its own typed body and answers with the completed steps.
export async function saveIdentity(token: string, body: IdentityBody) {
  const { data, error, response } = await publicApi.PUT('/api/public/candidates/{token}/identity', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export async function saveRightToWork(token: string, body: RightToWorkBody) {
  const { data, error, response } = await publicApi.PUT('/api/public/candidates/{token}/right-to-work', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export async function saveTaxAndBank(token: string, body: TaxAndBankBody) {
  const { data, error, response } = await publicApi.PUT('/api/public/candidates/{token}/tax-and-bank', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export async function saveHealth(token: string, body: HealthBody) {
  const { data, error, response } = await publicApi.PUT('/api/public/candidates/{token}/health', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export async function uploadPortalDocument(token: string, documentTypeId: number, file: File): Promise<PortalDocument> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/documents', {
    params: { path: { token } },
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
  throw new PortalApiError(error, response.status)
}

/** AC-11.10 / AC-11.11: the read-only view of a finished candidate; a 403 `locked` means the link has expired meanwhile. */
export async function getPortalSummary(token: string): Promise<PortalSummary> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/summary', {
    params: { path: { token } },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-11.2: asks for a new link by email; the address is never sent or returned (202, no body). */
export async function resendPortalLink(token: string): Promise<void> {
  const { error, response } = await publicApi.POST('/api/public/candidates/{token}/resend-link', {
    params: { path: { token } },
  })
  if (response.ok) return
  throw new PortalApiError(error, response.status)
}

export type PortalAgreement = components['schemas']['CandidateAgreementResponse']

/** Step 2: the terms of the generated agreement (403 no_agreement outside ContractReady). */
export async function getPortalAgreement(token: string): Promise<PortalAgreement> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/agreement', {
    params: { path: { token } },
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** The unsigned draft of the agreement as a PDF. */
export async function downloadPortalAgreement(token: string): Promise<Blob> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/agreement/pdf', {
    params: { path: { token } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

export type SignBody = components['schemas']['SignAgreementRequest']
export type SignResult = components['schemas']['SignAgreementResponse']

/** AC-14.2: signs the agreement. 400 carries field errors (AC-14.5), 403 `no_agreement` / `expired` / `closed` the block. */
export async function signPortalAgreement(token: string, body: SignBody): Promise<SignResult> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/agreement/sign', {
    params: { path: { token } },
    body,
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}

/** AC-14.9: the sealed signed agreement as a PDF. */
export async function downloadSignedPortalAgreement(token: string): Promise<Blob> {
  const { data, error, response } = await publicApi.GET('/api/public/candidates/{token}/agreement/signed', {
    params: { path: { token } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new PortalApiError(error, response.status)
}
