import { api } from '@/api/client'
import { ApiFieldError } from '@/api/api-field-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Employee = components['schemas']['EmployeeSummary']
export type EmployeeDetail = components['schemas']['EmployeeDetail']
export type LifecycleStatus = components['schemas']['LifecycleStatus']

type Problem = components['schemas']['ProblemDetails'] | components['schemas']['ValidationProblemDetails']

/** A failed Employees call. `status` tells a missing employee (404) from other failures. */
export class EmployeeApiError extends ApiFieldError {
  readonly status: number | undefined

  constructor(problem: Problem | undefined, status?: number) {
    super(problem)
    this.name = 'EmployeeApiError'
    this.status = status
  }
}

export { employeesQueryKey }
/** The one key of an employee list query, so the page and the assignment dialog cache the same data. */
export const employeeListKey = (status?: string, siteId?: string) =>
  [...employeesQueryKey, 'list', status ?? 'all', siteId || 'any'] as const
export const employeeDetailKey = (id: string) => [...employeesQueryKey, 'detail', id] as const

/** Every lifecycle status: drives the filter pills. */
export const lifecycleStatuses: readonly LifecycleStatus[] = ['OnboardingInProgress']

/** Newest first, as the server returns it. `lifecycleStatus` and `siteId` (an active assignment there) filter on the server. */
export async function listEmployees(lifecycleStatus?: LifecycleStatus, siteId?: string): Promise<Employee[]> {
  const { data, error, response } = await api.GET('/api/admin/employees', {
    params: { query: { lifecycleStatus, siteId } },
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

export async function getEmployee(id: string): Promise<EmployeeDetail> {
  const { data, error, response } = await api.GET('/api/admin/employees/{id}', { params: { path: { id } } })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

export type EmployeeUpdate = components['schemas']['UpdateEmployeeRequest']
export type EmployeeDocument = components['schemas']['DocumentResponse']
export type EmployeeHistoryEntry = components['schemas']['EmployeeHistoryEntry']

/** Whole-object replace: an empty optional field clears it. */
export async function updateEmployee(id: string, body: EmployeeUpdate): Promise<EmployeeDetail> {
  const { data, error, response } = await api.PUT('/api/admin/employees/{id}', { params: { path: { id } }, body })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

export async function uploadEmployeeDocument(id: string, documentTypeId: number, file: File): Promise<EmployeeDocument> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/documents', {
    params: { path: { id } },
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('file', file, file.name)
      form.append('documentTypeId', String(documentTypeId))
      return form
    },
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
