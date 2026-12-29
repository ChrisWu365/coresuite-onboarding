import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { EmployeeListQuery } from '@/api/employees-list-api'
import type { components } from '@/api/schema'

export type BulkResult = components['schemas']['BulkResult']
export type BulkPerson = components['schemas']['BulkPerson']
export type BulkOutcome = components['schemas']['BulkOutcome']
export type EmployeeSelection = components['schemas']['EmployeeSelection']
export type AssignSiteBody = components['schemas']['BulkAssignSiteRequest']
export type AssignDocumentsBody = components['schemas']['BulkAssignHsDocumentsRequest']
export type EmailLinksBody = components['schemas']['BulkEmailHsLinksRequest']

type Answer = { data?: BulkResult; error?: ConstructorParameters<typeof ApiFieldError>[0]; response: Response }

function unwrap({ data, error, response }: Answer): BulkResult {
  if (data) return data
  // A proxy answers with a page of its own, not with a problem: only the status says something then.
  throw new ApiFieldError(typeof error === 'object' ? error : undefined, response.status)
}

/** Who matches the list's filters, search and order, on all its pages (the first 500). */
export async function listEmployeeIds(list: EmployeeListQuery): Promise<EmployeeSelection> {
  const query = { ...list }
  delete query.page
  const { data, error, response } = await api.GET('/api/admin/employees/ids', { params: { query } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

export const bulkAssignSite = async (body: AssignSiteBody) => unwrap(await api.POST('/api/admin/employees/bulk/site', { body }))

export const bulkAssignDocuments = async (body: AssignDocumentsBody) =>
  unwrap(await api.POST('/api/admin/employees/bulk/hs-documents', { body }))

export const bulkEmailLinks = async (body: EmailLinksBody) =>
  unwrap(await api.POST('/api/admin/employees/bulk/hs-links/email', { body }))
