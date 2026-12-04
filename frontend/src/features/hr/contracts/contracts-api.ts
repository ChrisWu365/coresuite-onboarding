import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import { employeesQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type Contract = components['schemas']['ContractResponse']
export type ContractStatus = components['schemas']['ContractStatus']

export const contractsKey = (employeeId: string) => [...employeesQueryKey, 'contracts', employeeId] as const

/** Newest first: the server's order. 404 = employee missing. */
export async function listContracts(employeeId: string): Promise<Contract[]> {
  const { data, error, response } = await api.GET('/api/admin/employees/{employeeId}/contracts', {
    params: { path: { employeeId } },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field errors (`title`, `file`), 404 = employee missing, 409 under `errors.status`. */
export async function uploadContract(employeeId: string, title: string, file: File): Promise<Contract> {
  const { data, error, response } = await api.POST('/api/admin/employees/{employeeId}/contracts', {
    params: { path: { employeeId } },
    // The generated type only describes the form fields; the multipart body itself is built here.
    body: {},
    bodySerializer: () => {
      const form = new FormData()
      form.append('title', title)
      form.append('file', file, file.name)
      return form
    },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = contract missing, 409 = no longer cancellable. */
export async function cancelContract(id: string): Promise<Contract> {
  const { data, error, response } = await api.POST('/api/admin/contracts/{id}/cancel', { params: { path: { id } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** Only these can be cancelled (backend state machine: `ReadyToSend` / `Sent` --Cancel--> `Cancelled`). */
export function canCancel(status: ContractStatus): boolean {
  return status === 'ReadyToSend' || status === 'Sent'
}
