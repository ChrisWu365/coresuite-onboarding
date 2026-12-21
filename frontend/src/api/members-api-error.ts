import { ApiFieldError } from '@/api/api-field-error'

/**
 * A failed Members call. A 409 carries its message under `errors.status` (`errors.email` for an address that is already a
 * member or invited). The 502 (the invitation email could not be sent) carries a readable `detail`; it is mapped under
 * `status` so every dialog that shows a server message shows it.
 */
export class MembersApiError extends ApiFieldError {
  constructor(problem: ConstructorParameters<typeof ApiFieldError>[0], status?: number) {
    const detail = status === 502 ? (problem as { detail?: unknown } | undefined)?.detail : undefined
    super(typeof detail === 'string' && detail ? { errors: { status: [detail] } } : problem, status)
    this.name = 'MembersApiError'
  }
}
