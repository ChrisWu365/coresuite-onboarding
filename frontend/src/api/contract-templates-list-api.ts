import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type ContractTemplate = components['schemas']['ContractTemplateResponse']

/** Newest change first: the server's order. Read by the template pages and by the candidate invite's template picker. */
export async function listContractTemplates(): Promise<ContractTemplate[]> {
  const { data, error, response } = await api.GET('/api/admin/contract-templates')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
