import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { PlatformApiError } from '@/api/platform-api-error'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import type { TenantDetail } from './platform-api'

/** What the company page gives each dialog: the company as loaded, and what to do when the request worked or the company changed meanwhile. */
export type DialogProps = Readonly<{
  company: TenantDetail
  onClose: () => void
  onDone: (company: TenantDetail) => void
  /** AC-34.13: a 409 `tenant_stale`; the page closes the dialog and offers Reload. */
  onStale: () => void
}>

/** A stale company is handed to the page; any other refusal goes onto the form (the field it names, else the alert at the top). */
export function showFailure<T extends FieldValues>(form: UseFormReturn<T>, error: unknown, fields: FieldPath<T>[], onStale: () => void) {
  if (error instanceof PlatformApiError && error.stale) onStale()
  else showServerErrors(form, error, fields)
}
