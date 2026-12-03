import { ApiFieldError } from '@/api/api-field-error'
import type { components } from '@/api/schema'

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed Employees call. `status` tells a missing employee (404) from other failures. */
export class EmployeeApiError extends ApiFieldError {
  readonly status: number | undefined

  constructor(problem: Problem | undefined, status?: number) {
    super(problem)
    this.name = 'EmployeeApiError'
    this.status = status
  }
}
