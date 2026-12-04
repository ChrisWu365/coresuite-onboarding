import createClient from 'openapi-fetch'
import type { components, paths } from '@/api/schema'
import { CandidateApiError } from '@/api/candidate-api-error'

// The candidate is anonymous: this client deliberately has none of the auth middleware of
// `@/api/client` (no bearer token, and no sign-in redirect on a 401). The link token is the only credential.
const publicApi = createClient<paths>({ baseUrl: '/' })

export type PortalForm = components['schemas']['CandidateFormResponse']
export type PortalSubmission = components['schemas']['SubmitCandidateRequest']
export type PortalSubmitted = components['schemas']['CandidateSubmittedResponse']
export type PortalDocument = components['schemas']['DocumentResponse']

/** Why the portal cannot be used: the server's 403 `reason`, or 404 for an unknown link. */
export type PortalBlock = 'invalid' | 'expired' | 'locked'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

export const tooManyAttemptsMessage = 'Too many attempts. Please wait a minute and try again.'

/** A failed portal call. `block` is set when the link itself is unusable (404, or 403 expired / locked). */
export class PortalApiError extends CandidateApiError {
  readonly block: PortalBlock | undefined

  constructor(problem: Problem | undefined, httpStatus: number) {
    // AC-02.38: on 429 the server's detail text is not shown; the fixed message goes through the usual `status` field.
    super(httpStatus === 429 ? { errors: { status: [tooManyAttemptsMessage] } } : problem, httpStatus)
    this.name = 'PortalApiError'
    // `reason` is a ProblemDetails extension member, so it is not part of the generated type.
    const reason = (problem as { reason?: unknown } | undefined)?.reason
    if (httpStatus === 404) this.block = 'invalid'
    else if (httpStatus === 403 && (reason === 'expired' || reason === 'locked')) this.block = reason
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

export async function submitPortalForm(token: string, body: PortalSubmission): Promise<PortalSubmitted> {
  const { data, error, response } = await publicApi.POST('/api/public/candidates/{token}/submit', {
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
