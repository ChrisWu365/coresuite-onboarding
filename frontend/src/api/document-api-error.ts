import { ApiFieldError } from '@/api/api-field-error'

/** A failed document download. `status` tells a missing file (404) from other failures. */
export class DocumentApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'DocumentApiError'
  }
}
