import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { CandidateApiError } from '@/features/hr/candidates/candidates-api'
import { errorMessage } from '@/features/hr/candidates/use-candidate-action'
import {
  PortalApiError,
  submitPortalForm,
  type PortalBlock,
  type PortalForm as PortalFormData,
  type PortalSubmitted,
} from './portal-api'
import { portalFields, portalSchema, type PortalValues } from './portal-schema'

type Props = Readonly<{
  token: string
  initial: PortalFormData
  onSubmitted: (result: PortalSubmitted) => void
  onBlocked: (block: PortalBlock) => void
}>

const fields: { name: keyof PortalValues; label: string; type?: string; maxLength?: number }[] = [
  { name: 'dateOfBirth', label: 'Date of birth', type: 'date' },
  { name: 'phone', label: 'Phone', maxLength: 50 },
  { name: 'address', label: 'Address', maxLength: 500 },
  { name: 'emergencyContactName', label: 'Emergency contact name', maxLength: 200 },
  { name: 'emergencyContactPhone', label: 'Emergency contact phone', maxLength: 50 },
  { name: 'emergencyContactRelationship', label: 'Emergency contact relationship', maxLength: 100 },
]

export function PortalForm({ token, initial, onSubmitted, onBlocked }: Props) {
  const form = useForm<PortalValues>({
    resolver: zodResolver(portalSchema),
    defaultValues: Object.fromEntries(portalFields.map((name) => [name, initial[name] ?? ''])) as PortalValues,
  })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      onSubmitted(await submitPortalForm(token, values))
    } catch (error) {
      if (error instanceof PortalApiError && error.block) {
        onBlocked(error.block)
        return
      }
      const fieldErrors = error instanceof CandidateApiError ? error.fieldErrors : {}
      const rejected = portalFields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) form.setError(field, { message: fieldErrors[field]![0] })
      if (rejected.length === 0) form.setError('root', { message: errorMessage(error) })
    }
  })

  return (
    <form
      noValidate
      onSubmit={(event) => void onSubmit(event)}
      className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs"
    >
      <h2 className="text-base font-semibold">Personal and emergency contact details</h2>
      {fields.map(({ name, label, type, maxLength }) => (
        <div key={name} className="flex flex-col gap-1.5">
          <Label htmlFor={`portal-${name}`}>{label}</Label>
          <Input
            id={`portal-${name}`}
            type={type}
            maxLength={maxLength}
            aria-invalid={!!errors[name]}
            aria-describedby={errors[name] ? `portal-${name}-error` : undefined}
            {...form.register(name)}
          />
          {errors[name] && (
            <p id={`portal-${name}-error`} role="alert" className="text-xs text-rose-700">
              {errors[name].message}
            </p>
          )}
        </div>
      ))}
      {errors.root && (
        <p role="alert" className="text-sm text-rose-700">
          {errors.root.message}
        </p>
      )}
      <div>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Submitting…' : 'Submit my details'}
        </Button>
      </div>
    </form>
  )
}
