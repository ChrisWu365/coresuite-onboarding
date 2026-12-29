import type { UseFormRegisterReturn } from 'react-hook-form'
import { NativeSelect } from '@/components/ui/native-select'
import { workRightsOptions } from './onboarding-labels'
import { Field } from './text-field'

type Props = Readonly<{ id: string; registration: UseFormRegisterReturn; error?: string }>

/** The right to work status select, the same for the candidate (portal) and for HR. */
export function WorkRightsStatusField({ id, registration, error }: Props) {
  return (
    <Field id={id} label="Right to work status" error={error}>
      <NativeSelect id={id} aria-invalid={!!error} aria-describedby={error ? `${id}-error` : undefined} {...registration}>
        <option value="">Choose…</option>
        {workRightsOptions.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </NativeSelect>
    </Field>
  )
}
