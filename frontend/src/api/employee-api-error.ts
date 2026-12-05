import { ApiFieldError } from '@/api/api-field-error'

/** A failed Employees call. `status` tells a missing employee (404) from other failures. */
export class EmployeeApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'EmployeeApiError'
  }
}

/** 409 carrying the `missingItems` extension (activation blocked): the readiness items that are unmet. */
export class ActivationBlockedError extends EmployeeApiError {
  readonly missingItems: string[]

  constructor(missingItems: string[], ...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'ActivationBlockedError'
    this.missingItems = missingItems
  }
}
