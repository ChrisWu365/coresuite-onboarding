import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'

/**
 * Puts each server message on its field; the 409 (`status`) and anything unmapped become the form-level message.
 */
export function showServerErrors<T extends FieldValues>(form: UseFormReturn<T>, error: unknown, fields: FieldPath<T>[]) {
  const fieldErrors = error instanceof ApiFieldError ? error.fieldErrors : {}
  const rejected = fields.filter((field) => fieldErrors[field]?.[0])
  for (const field of rejected) form.setError(field, { message: fieldErrors[field]![0] })
  if (rejected.length === 0 || fieldErrors.status?.[0]) form.setError('root', { message: errorMessage(error) })
}
