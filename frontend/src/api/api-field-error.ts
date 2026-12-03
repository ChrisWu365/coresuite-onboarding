import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** Base of the feature API errors: carries the server's per-field messages (400 validation). */
export class ApiFieldError extends Error {
  readonly fieldErrors: Record<string, string[]>

  constructor(problem: Problem | undefined) {
    super(problem?.title ?? 'The request failed')
    this.name = 'ApiFieldError'
    this.fieldErrors = (problem && 'errors' in problem && problem.errors) || {}
  }
}
