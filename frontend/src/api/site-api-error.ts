import { ApiFieldError } from '@/api/api-field-error'

/** A failed Sites call. `fieldErrors` carries the server's per-field messages (400 validation, 409 duplicate name). */
export class SiteApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'SiteApiError'
  }
}
