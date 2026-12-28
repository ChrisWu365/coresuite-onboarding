import { ApiFieldError } from '@/api/api-field-error'

/** The `activeAssignmentCount` extension of a site-deactivation 409; it is not in the OpenAPI schema. */
function activeAssignmentCountOf(problem: unknown): number | undefined {
  if (typeof problem !== 'object' || problem === null || !('activeAssignmentCount' in problem)) return undefined
  const count = problem.activeAssignmentCount
  return typeof count === 'number' && Number.isInteger(count) && count >= 0 ? count : undefined
}

/**
 * A failed Sites call. `fieldErrors` carries the server's per-field messages (400 validation, 409 duplicate name);
 * `activeAssignmentCount` is set when a deactivation was refused because the site still has active assignments.
 */
export class SiteApiError extends ApiFieldError {
  readonly activeAssignmentCount: number | undefined

  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'SiteApiError'
    this.activeAssignmentCount = args[1] === 409 ? activeAssignmentCountOf(args[0]) : undefined
  }
}
