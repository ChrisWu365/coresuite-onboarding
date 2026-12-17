import createClient from 'openapi-fetch'
import { ApiFieldError } from '@/api/api-field-error'
import type { components, paths } from '@/api/schema'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'

// The employee is anonymous: this client deliberately has none of the auth middleware of `@/api/client`
// (no bearer token, no sign-in redirect on a 401). The link token is the only credential.
const publicApi = createClient<paths>({ baseUrl: '/' })

export type HsPortal = components['schemas']['HsPortalResponse']
export type HsPortalItem = components['schemas']['HsPortalItemResponse']

/** Why the link cannot be used: the server's 403 `reason`, or 404 for an unknown (or replaced) link. */
export type HsPortalBlock = 'invalid' | 'expired' | 'locked' | 'unavailable'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed portal call. `block` is set when the link itself is unusable; 409 = the item was superseded. */
export class HsPortalApiError extends ApiFieldError {
  readonly block: HsPortalBlock | undefined

  constructor(problem: Problem | undefined, httpStatus: number) {
    super(httpStatus === 429 ? { errors: { status: [tooManyAttemptsMessage] } } : problem, httpStatus)
    this.name = 'HsPortalApiError'
    // `reason` is a ProblemDetails extension member, so it is not part of the generated type.
    const reason = (problem as { reason?: unknown } | undefined)?.reason
    if (httpStatus === 404) this.block = 'invalid'
    else if (httpStatus === 403 && (reason === 'expired' || reason === 'locked' || reason === 'unavailable')) this.block = reason
  }
}

export const hsPortalKey = (token: string) => ['hs-portal', token] as const

export async function getHsPortal(token: string): Promise<HsPortal> {
  const { data, error, response } = await publicApi.GET('/api/public/hs/{token}', { params: { path: { token } } })
  if (data) return data
  throw new HsPortalApiError(error, response.status)
}

/** The exact version's PDF. 404 here means the item is no longer visible (superseded). */
export async function downloadHsPortalItem(token: string, acknowledgementId: string): Promise<Blob> {
  const { data, error, response } = await publicApi.GET('/api/public/hs/{token}/acknowledgements/{acknowledgementId}/content', {
    params: { path: { token, acknowledgementId } },
    parseAs: 'blob',
  })
  if (data) return data
  throw new HsPortalApiError(error, response.status)
}

/** Idempotent: acknowledging an acknowledged item returns it unchanged. 409 = superseded. */
export async function acknowledgeHsPortalItem(token: string, acknowledgementId: string): Promise<HsPortalItem> {
  const { data, error, response } = await publicApi.POST('/api/public/hs/{token}/acknowledgements/{acknowledgementId}', {
    params: { path: { token, acknowledgementId } },
  })
  if (data) return data.item
  throw new HsPortalApiError(error, response.status)
}
