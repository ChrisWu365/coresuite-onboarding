import type { QueryClient } from '@tanstack/react-query'
import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { employeesQueryKey, siteAssignmentsKey } from '@/api/query-keys'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'

/** Assigning or ending changes the employee pages and that site's assignment list. */
export function refreshAssignments(queryClient: QueryClient, siteId: string) {
  return Promise.all([
    queryClient.invalidateQueries({ queryKey: employeesQueryKey }),
    queryClient.invalidateQueries({ queryKey: siteAssignmentsKey(siteId) }),
  ])
}

/**
 * Puts each server message on its field; the 409 (`status`) and anything unmapped become the form-level message.
 */
export function showServerErrors<T extends FieldValues>(form: UseFormReturn<T>, error: unknown, fields: FieldPath<T>[]) {
  const fieldErrors = error instanceof ApiFieldError ? error.fieldErrors : {}
  const rejected = fields.filter((field) => fieldErrors[field]?.[0])
  for (const field of rejected) form.setError(field, { message: fieldErrors[field]![0] })
  if (rejected.length === 0 || fieldErrors.status?.[0]) form.setError('root', { message: errorMessage(error) })
}

export const selectClass = 'h-8 rounded-lg border border-input bg-transparent px-2 text-sm'
