import type { ReactNode } from 'react'
import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { PortalApiError, type PortalBlock, type PortalForm, type PortalStep } from './portal-api'

/** What every wizard step receives. `onSaved` takes the server's list of completed steps and opens the next step. */
export type StepProps = Readonly<{
  token: string
  form: PortalForm
  onSaved: (completedSteps: PortalStep[]) => Promise<void>
  onBack?: () => void
  onBlocked: (block: PortalBlock) => void
}>

/**
 * Runs a step's save. A dead link (403 / 404) swaps the page through `onBlocked`; any other failure is put on the
 * fields the server named (or on the form when none matches).
 */
export async function runSave<T extends FieldValues>(
  form: UseFormReturn<T>,
  fields: FieldPath<T>[],
  onBlocked: (block: PortalBlock) => void,
  save: () => Promise<void>,
) {
  try {
    await save()
  } catch (error) {
    if (error instanceof PortalApiError && error.block) onBlocked(error.block)
    else showServerErrors(form, error, fields)
  }
}

type ShellProps = Readonly<{
  title: string
  onSubmit: () => void
  onBack?: () => void
  pending: boolean
  rootError?: string
  children: ReactNode
}>

/** One step's frame: heading, fields, the form-level error and the Back / Next buttons (stacked on a phone). */
export function StepShell({ title, onSubmit, onBack, pending, rootError, children }: ShellProps) {
  return (
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        onSubmit()
      }}
      className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6"
    >
      <h2 className="text-base font-semibold">{title}</h2>
      {children}
      {rootError && (
        <p role="alert" className="text-sm text-rose-700">
          {rootError}
        </p>
      )}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-between">
        {onBack ? (
          <Button type="button" variant="secondary" disabled={pending} onClick={onBack}>
            Back
          </Button>
        ) : (
          <span />
        )}
        <Button type="submit" disabled={pending}>
          {pending ? 'Saving…' : 'Next'}
        </Button>
      </div>
    </form>
  )
}
