import type { ReactNode } from 'react'
import type { UseFormRegisterReturn } from 'react-hook-form'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type FieldProps = Readonly<{ id: string; label: string; error?: string; hint?: string; children: ReactNode }>

/** A label, its control, an optional hint and the field's error message. */
export function Field({ id, label, error, hint, children }: FieldProps) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      {children}
      {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
      {error && (
        <p id={`${id}-error`} role="alert" className="text-xs text-danger">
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
