import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Employee = components['schemas']['EmployeeSummary']
export type LifecycleStatus = components['schemas']['LifecycleStatus']

/** The one key of an employee list query, so the page and the assignment dialog cache the same data. */
export const employeeListKey = () => [...employeesQueryKey, 'list'] as const

/** Newest first, as the server returns it. */
export async function listEmployees(): Promise<Employee[]> {
  const { data, error, response } = await api.GET('/api/admin/employees')
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
