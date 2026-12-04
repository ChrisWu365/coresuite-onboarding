import { ApiFieldError } from '@/api/api-field-error'

/** A failed current-user call. `message` is ready to show; `status` 401 means the session was rejected. */
export class MeApiError extends ApiFieldError {
  constructor(message: string, status: number) {
    super({ title: message }, status)
    this.name = 'MeApiError'
  }
}
