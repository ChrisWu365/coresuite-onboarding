import type { LifecycleStatus } from '@/api/employees-list-api'
import { api } from '@/api/client'
import { ActivationBlockedError, EmployeeApiError } from '@/api/employee-api-error'
import type { components } from '@/api/schema'

export type EmployeeDetail = components['schemas']['EmployeeDetail']


/** Every lifecycle status: drives the filter pills. */
export const lifecycleStatuses: readonly LifecycleStatus[] = ['OnboardingInProgress', 'Active', 'OffboardingInProgress', 'Inactive']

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

/**
 * Activates an onboarding employee. Without `overrideReason` unmet readiness items answer 409 with the list under
 * `missingItems` (an `ActivationBlockedError`); 400 = invalid `overrideReason`; any other 409 = transition refused.
 */
export async function activateEmployee(id: string, overrideReason?: string): Promise<EmployeeDetail> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/activate', {
    params: { path: { id } },
    body: { overrideReason: overrideReason ?? null },
  })
  if (data) return data
  // The generated type does not describe problem extensions: read the one list we need defensively.
  const missing = (error as { missingItems?: unknown } | undefined)?.missingItems
  if (response.status === 409 && Array.isArray(missing)) {
    throw new ActivationBlockedError(missing.map(String), error, response.status)
  }
  throw new EmployeeApiError(error, response.status)
}

/** Starts offboarding of an onboarding or active employee. 400 = invalid date / notes; 409 = transition refused. */
export async function startOffboarding(id: string, offboardingDate: string, notes: string | null): Promise<EmployeeDetail> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/offboarding', {
    params: { path: { id } },
    body: { offboardingDate, notes },
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}

/** Completes offboarding (the employee becomes Inactive and its site assignments end). 409 = transition refused. */
export async function completeOffboarding(id: string): Promise<EmployeeDetail> {
  const { data, error, response } = await api.POST('/api/admin/employees/{id}/offboarding/complete', {
    params: { path: { id } },
  })
  if (data) return data
  throw new EmployeeApiError(error, response.status)
}
