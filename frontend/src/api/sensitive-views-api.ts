import { api } from '@/api/client'
import { ApiFieldError } from '@/api/api-field-error'
import type { components } from '@/api/schema'

export type SensitiveViewEntry = components['schemas']['SensitiveViewEntry']
export type SensitiveViewPage = components['schemas']['SensitiveViewPage']
export type SensitiveViewSubject = 'candidates' | 'employees'

/** A failed read of the view log. */
export class SensitiveViewsApiError extends ApiFieldError {
  constructor(...args: ConstructorParameters<typeof ApiFieldError>) {
    super(...args)
    this.name = 'SensitiveViewsApiError'
  }
}

/** One page of the log (20 entries, newest first); `before` is the id of the last entry of the previous page. Owners only (AC-41.14). */
export async function getSensitiveViews(subject: SensitiveViewSubject, id: string, before?: string): Promise<SensitiveViewPage> {
  const params = { path: { id }, query: { before } }
  const { data, error, response } =
    subject === 'candidates'
      ? await api.GET('/api/admin/candidates/{id}/sensitive-views', { params })
      : await api.GET('/api/admin/employees/{id}/sensitive-views', { params })
  if (data) return data
  throw new SensitiveViewsApiError(error, response.status)
}
