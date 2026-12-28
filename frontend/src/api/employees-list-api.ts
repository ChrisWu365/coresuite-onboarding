import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Employee = components['schemas']['EmployeeSummary']
export type LifecycleStatus = components['schemas']['LifecycleStatus']
export type EmployeeTask = components['schemas']['EmployeeTask']

/** The one key of an employee list query, so the page and the assignment dialog cache the same data. */
export const employeeListKey = () => [...employeesQueryKey, 'list'] as const

/** The people of one dashboard task; under the employees key, so what refreshes the list refreshes these too. */
export const employeeTaskKey = (task: EmployeeTask) => [...employeesQueryKey, 'task', task] as const

/** Newest first, as the server returns it. `task` lists exactly the people that dashboard task counts. */
export async function listEmployees(task?: EmployeeTask): Promise<Employee[]> {
  const { data, error, response } = await api.GET('/api/admin/employees', { params: { query: { task } } })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
