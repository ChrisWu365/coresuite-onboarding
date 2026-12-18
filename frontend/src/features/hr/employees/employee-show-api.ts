import { api } from '@/api/client'
import { EmployeeApiError } from '@/api/employee-api-error'
import type { components } from '@/api/schema'

type Schemas = components['schemas']
export type EmployeePersonalPart = Schemas['EmployeePersonalPart']
export type EmployeeViewPurpose = Schemas['EmployeeViewPurpose']
export type EmployeePersonalDetails = Schemas['EmployeePersonalDetailsResponse']

/** One card of the employee's personal details in full; writes one entry in the view log (AC-41.2, AC-41.4). */
export async function showEmployeePersonal(id: string, part: EmployeePersonalPart, purpose: EmployeeViewPurpose): Promise<EmployeePersonalDetails> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/personal-details', { params: { path: { id } }, body: { part, purpose } })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
