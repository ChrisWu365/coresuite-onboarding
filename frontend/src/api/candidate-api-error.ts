import { ApiFieldError } from '@/api/api-field-error'

/** A failed Candidates call. `status` tells a missing candidate (404) from other failures. */
export class CandidateApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'CandidateApiError'
  }
}
