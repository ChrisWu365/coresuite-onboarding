import { ApiFieldError } from '@/api/api-field-error'
import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed Candidates call. `fieldErrors` carries the server's per-field messages (400 validation). */
export class CandidateApiError extends ApiFieldError {
  constructor(problem: Problem | undefined) {
    super(problem)
    this.name = 'CandidateApiError'
  }
}
