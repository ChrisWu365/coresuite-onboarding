import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Employee = components['schemas']['EmployeeSummary']
export type LifecycleStatus = components['schemas']['LifecycleStatus']

/** The one key of an employee list query, so the page and the assignment dialog cache the same data. */
export const employeeListKey = (status?: string, siteId?: string) =>
  [...employeesQueryKey, 'list', status ?? 'all', siteId || 'any'] as const

/** Newest first, as the server returns it. `lifecycleStatus` and `siteId` (an active assignment there) filter on the server. */
export async function listEmployees(lifecycleStatus?: LifecycleStatus, siteId?: string): Promise<Employee[]> {
  const { data, error, response } = await api.GET('/api/admin/employees', {
    params: { query: { lifecycleStatus, siteId } },
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
