import type { ReactNode } from 'react'
import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { PortalCard } from '@/features/hr/shared/portal-states'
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

/** One step's card: heading, fields, the form-level error, then Next above Back (full-width 48 px buttons). */
export function StepShell({ title, onSubmit, onBack, pending, rootError, children }: ShellProps) {
  return (
    <PortalCard title={title} level={2}>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
        className="flex flex-col gap-4"
      >
        {children}
        {rootError && (
          <p role="alert" className="text-sm text-danger">
            {rootError}
          </p>
        )}
        <div className="flex flex-col gap-2.5 pt-1">
          <Button type="submit" size="lg" className="w-full" disabled={pending}>
            {pending ? 'Saving…' : 'Next'}
          </Button>
          {onBack && (
            <Button type="button" size="lg" variant="secondary" className="w-full" disabled={pending} onClick={onBack}>
              Back
            </Button>
          )}
        </div>
      </form>
    </PortalCard>
  )
}
