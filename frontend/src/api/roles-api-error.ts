import { ApiFieldError } from '@/api/api-field-error'

type Extensions = { reason?: unknown; memberCount?: unknown; pendingInvitationCount?: unknown }

/**
 * A failed Roles call. A taken name and missing needs sit under their field, a stale version under `version`, a role in use
 * under `status` with `reason` `role_in_use` and both numbers (problem extensions, which the generated type does not list).
 */
export class RolesApiError extends ApiFieldError {
  readonly reason: string | undefined
  readonly memberCount: number
  readonly pendingInvitationCount: number

  constructor(problem: ConstructorParameters<typeof ApiFieldError>[0], status?: number) {
    super(problem, status)
    this.name = 'RolesApiError'
    const extensions = (problem ?? {}) as Extensions
    this.reason = typeof extensions.reason === 'string' ? extensions.reason : undefined
    this.memberCount = Number(extensions.memberCount ?? 0)
    this.pendingInvitationCount = Number(extensions.pendingInvitationCount ?? 0)
  }
}
