import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components, paths } from '@/api/schema'

export type Employee = components['schemas']['EmployeeSummary']
export type LifecycleStatus = components['schemas']['LifecycleStatus']
export type EmployeeTask = components['schemas']['EmployeeTask']

export type EmployeePage = components['schemas']['EmployeePage']
export type EmployeeListQuery = NonNullable<paths['/api/admin/employees']['get']['parameters']['query']>
export type EmployeeSort = components['schemas']['EmployeeSort']
export type EmployeeChoice = components['schemas']['EmployeeChoice']

/** Under the employees key, like the choices, so what refreshes an employee refreshes these too. */
export const employeeListKey = (query: EmployeeListQuery) => [...employeesQueryKey, 'list', query] as const

/** The one key of the dialogs' choices, so they cache the same data. */
export const employeeChoicesKey = [...employeesQueryKey, 'choices'] as const

/** One page. `task` lists exactly the people that dashboard task counts. */
export async function listEmployees(query: EmployeeListQuery = {}): Promise<EmployeePage> {
  const { data, error, response } = await api.GET('/api/admin/employees', { params: { query } })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

/** Everyone who is not Inactive, by name: what a dialog offers to choose from. */
export async function listEmployeeChoices(): Promise<EmployeeChoice[]> {
  const { data, error, response } = await api.GET('/api/admin/employees/choices')
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
