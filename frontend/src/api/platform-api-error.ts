import { ApiFieldError } from '@/api/api-field-error'

/**
 * A failed platform call. The server names the cause of a 403 / 409 in the problem's `reason` extension: `platform_forbidden`
 * (the account has no platform right, AC-34.3) and `tenant_stale` (someone else changed the company, AC-34.13). The 502
 * (the invitation email could not be sent) carries a readable `detail`, mapped under `status` like the members API does.
 */
export class PlatformApiError extends ApiFieldError {
  readonly reason: string | undefined

  constructor(problem: ConstructorParameters<typeof ApiFieldError>[0], status?: number) {
    const extra = problem as { detail?: unknown; reason?: unknown } | undefined
    super(status === 502 && typeof extra?.detail === 'string' && extra.detail ? { errors: { status: [extra.detail] } } : problem, status)
    this.name = 'PlatformApiError'
    this.reason = typeof extra?.reason === 'string' ? extra.reason : undefined
  }

  /** The signed-in account may not use the platform pages. */
  get refused() {
    return this.status === 403 && this.reason === 'platform_forbidden'
  }

  /** The company changed since the page loaded it: reload before trying again. */
  get stale() {
    return this.status === 409 && this.reason === 'tenant_stale'
  }
}
