import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type Assignment = components['schemas']['EmployeeSiteResponse']
export type SiteAssignment = components['schemas']['SiteAssignmentResponse']
export type AssignSiteInput = components['schemas']['AssignSiteRequest']

/** 404 = employee missing, 409 under `errors.status`, 400 under the field keys. */
export async function assignSite(employeeId: string, body: AssignSiteInput): Promise<Assignment> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/sites', {
    params: { path: { id: employeeId } },
    body,
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

export async function endAssignment(employeeId: string, assignmentId: string, endDate: string): Promise<Assignment> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/sites/{assignmentId}/end', {
    params: { path: { id: employeeId, assignmentId } },
    body: { endDate },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** Active first, then ended, newest start first: the server's order. */
export async function listSiteAssignments(siteId: string): Promise<SiteAssignment[]> {
  const { data, error, response } = await api.GET('/api/admin/sites/{id}/assignments', { params: { path: { id: siteId } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
