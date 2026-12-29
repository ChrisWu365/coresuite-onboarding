import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import { emailOutboxPrefix } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type EmailOutboxItem = components['schemas']['EmailOutboxItemResponse']
export type EmailOutboxPage = components['schemas']['EmailOutboxPageResponse']
export type EmailOutboxKind = components['schemas']['EmailOutboxKind']
export type EmailOutboxStatus = components['schemas']['EmailOutboxStatus']
export type RetryAllResult = components['schemas']['RetryFailedEmailsResponse']

export { emailOutboxPrefix }
export const emailOutboxKey = (status: EmailOutboxStatus | undefined, page: number) =>
  [...emailOutboxPrefix, status ?? 'all', page] as const

/** One page (50 jobs), newest first. A page past the end is empty with the real `totalCount`. */
export async function listEmailOutbox(status: EmailOutboxStatus | undefined, page: number): Promise<EmailOutboxPage> {
  const { data, error, response } = await api.GET('/api/admin/email-outbox', {
    params: { query: { status, page } },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = job missing, 409 = not failed or the employee already has a pending email (message under `status`). */
export async function retryEmail(id: string): Promise<EmailOutboxItem> {
  const { data, error, response } = await api.POST('/api/admin/email-outbox/{id}/retry', { params: { path: { id } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 409 = a concurrent queue insert: nothing changed, the admin can click again. */
export async function retryAllFailedEmails(): Promise<RetryAllResult> {
  const { data, error, response } = await api.POST('/api/admin/email-outbox/retry-failed')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
