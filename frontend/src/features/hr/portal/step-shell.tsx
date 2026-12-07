import type { ReactNode } from 'react'
import type { FieldPath, FieldValues, UseFormReturn, UseFormRegisterReturn } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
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
          <Button type="button" variant="outline" disabled={pending} onClick={onBack}>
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

type FieldProps = Readonly<{ id: string; label: string; error?: string; hint?: string; children: ReactNode }>

/** A label, its control, an optional hint and the field's error message. */
export function Field({ id, label, error, hint, children }: FieldProps) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      {children}
      {hint && <p className="text-xs text-slate-500">{hint}</p>}
      {error && (
        <p id={`${id}-error`} role="alert" className="text-xs text-rose-700">
          {error}
        </p>
      )}
    </div>
  )
}

type TextFieldProps = Readonly<{
  id: string
  label: string
  registration: UseFormRegisterReturn
  error?: string
  hint?: string
  type?: string
  maxLength?: number
  inputMode?: 'text' | 'numeric' | 'decimal' | 'tel'
  autoComplete?: string
}>

export function TextField({ id, label, registration, error, hint, type, maxLength, inputMode, autoComplete }: TextFieldProps) {
  return (
    <Field id={id} label={label} error={error} hint={hint}>
      <Input
        id={id}
        type={type}
        maxLength={maxLength}
        inputMode={inputMode}
        autoComplete={autoComplete}
        aria-invalid={!!error}
        aria-describedby={error ? `${id}-error` : undefined}
        {...registration}
      />
    </Field>
  )
}

export const selectClass = 'h-9 w-full rounded-lg border border-input bg-transparent px-2 text-base md:text-sm'
