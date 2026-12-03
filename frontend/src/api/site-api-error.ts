import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed Sites call. `fieldErrors` carries the server's per-field messages (400 validation, 409 duplicate name). */
export class SiteApiError extends Error {
  readonly fieldErrors: Record<string, string[]>

  constructor(problem: Problem | undefined) {
    super(problem?.title ?? 'The request failed')
    this.name = 'SiteApiError'
    this.fieldErrors = (problem && 'errors' in problem && problem.errors) || {}
  }
}
