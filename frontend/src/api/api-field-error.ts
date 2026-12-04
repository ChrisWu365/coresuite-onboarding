import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** Base of the feature API errors: carries the HTTP `status` and the server's per-field messages (400 validation). */
export class ApiFieldError extends Error {
  readonly status: number | undefined
  readonly fieldErrors: Record<string, string[]>

  constructor(problem: Problem | undefined, status?: number) {
    super(problem?.title ?? 'The request failed')
    this.name = 'ApiFieldError'
    this.status = status
    this.fieldErrors = (problem && 'errors' in problem && problem.errors) || {}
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
