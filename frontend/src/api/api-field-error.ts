import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** AC-31.21: what every action shows when the server refuses it because the member's role lacks the permission. */
export const permissionDeniedMessage = 'You do not have permission to do this.'

/** Base of the feature API errors: carries the HTTP `status` and the server's per-field messages (400 validation). */
export class ApiFieldError extends Error {
  readonly status: number | undefined
  readonly fieldErrors: Record<string, string[]>
  /** The role lacks the permission (403 `permission_denied`): every action shows `permissionDeniedMessage`. */
  readonly permissionDenied: boolean

  constructor(problem: Problem | undefined, status?: number) {
    // The 403's `reason` is a problem extension the generated type does not list. Shown under `status` like a 409, so every form and dialog that shows a server message shows it.
    const denied = status === 403 && (problem as { reason?: unknown } | undefined)?.reason === 'permission_denied'
    super(denied ? permissionDeniedMessage : (problem?.title ?? 'The request failed'))
    this.name = 'ApiFieldError'
    this.status = status
    this.permissionDenied = denied
    this.fieldErrors = denied ? { status: [permissionDeniedMessage] } : (problem && 'errors' in problem && problem.errors) || {}
  }
}

/** First server message: `status` (409), then `reason`, then any other field. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiFieldError) {
    const { status, reason } = error.fieldErrors
    const message = status?.[0] ?? reason?.[0] ?? Object.values(error.fieldErrors).find((m) => m[0])?.[0]
    if (message) return message
  }
  return 'The action failed. Please try again.'
}

/** The message of a failed download: the permission one when the role was refused, otherwise `fallback`. */
export function failureMessage(error: unknown, fallback: string): string {
  return error instanceof ApiFieldError && error.permissionDenied ? permissionDeniedMessage : fallback
}
