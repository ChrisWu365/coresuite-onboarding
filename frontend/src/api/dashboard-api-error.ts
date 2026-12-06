import { ApiFieldError } from '@/api/api-field-error'

/** A failed dashboard call. The panels only show a generic message and a Retry, so it adds nothing to the base class. */
export class DashboardApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'DashboardApiError'
  }
}
