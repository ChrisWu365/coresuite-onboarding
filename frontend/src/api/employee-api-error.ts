import { ApiFieldError } from '@/api/api-field-error'

/** A failed Employees call. `status` tells a missing employee (404) from other failures. */
export class EmployeeApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'EmployeeApiError'
  }
}
