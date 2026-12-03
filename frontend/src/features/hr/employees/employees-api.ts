import type { LifecycleStatus } from '@/api/employees-list-api'
import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type EmployeeDetail = components['schemas']['EmployeeDetail']

export const employeeDetailKey = (id: string) => [...employeesQueryKey, 'detail', id] as const

/** Every lifecycle status: drives the filter pills. */
export const lifecycleStatuses: readonly LifecycleStatus[] = ['OnboardingInProgress']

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
