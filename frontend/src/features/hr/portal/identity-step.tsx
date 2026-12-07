import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { saveIdentity } from './portal-api'
import { identityFields, identitySchema, type IdentityValues } from './step-schemas'
import { TextField } from '@/features/hr/shared/text-field'
import { runSave, StepShell, type StepProps } from './step-shell'

const fields: { name: keyof IdentityValues; label: string; type?: string; maxLength: number; inputMode?: 'tel'; autoComplete?: string }[] = [
  { name: 'legalFirstName', label: 'Legal first name', maxLength: 100, autoComplete: 'given-name' },
  { name: 'legalMiddleName', label: 'Legal middle name (optional)', maxLength: 100, autoComplete: 'additional-name' },
  { name: 'legalLastName', label: 'Legal last name', maxLength: 100, autoComplete: 'family-name' },
  { name: 'dateOfBirth', label: 'Date of birth', type: 'date', maxLength: 10, autoComplete: 'bday' },
  { name: 'address', label: 'Residential address', maxLength: 500, autoComplete: 'street-address' },
  { name: 'phone', label: 'Mobile phone', type: 'tel', maxLength: 50, inputMode: 'tel', autoComplete: 'tel' },
  { name: 'emergencyContactName', label: 'Emergency contact name', maxLength: 200 },
  { name: 'emergencyContactRelationship', label: 'Emergency contact relationship', maxLength: 100 },
  { name: 'emergencyContactPhone', label: 'Emergency contact phone', type: 'tel', maxLength: 50, inputMode: 'tel' },
]

/** Step 1 (AC-10.8): legal names, date of birth, address, mobile phone and the emergency contact. */
export function IdentityStep({ token, form: saved, onSaved, onBack, onBlocked }: StepProps) {
  const { onboarding: o } = saved
  const form = useForm<IdentityValues>({
    resolver: zodResolver(identitySchema),
    defaultValues: {
      legalFirstName: o.legalFirstName ?? '',
      legalMiddleName: o.legalMiddleName ?? '',
      legalLastName: o.legalLastName ?? '',
      dateOfBirth: saved.dateOfBirth ?? '',
      address: saved.address ?? '',
      // The invite's mobile number pre-fills the step until the candidate changes it.
      phone: saved.phone ?? '',
      emergencyContactName: saved.emergencyContactName ?? '',
      emergencyContactRelationship: saved.emergencyContactRelationship ?? '',
      emergencyContactPhone: saved.emergencyContactPhone ?? '',
    },
  })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit((values) =>
    runSave(form, [...identityFields], onBlocked, async () => {
      const saved = await saveIdentity(token, { ...values, legalMiddleName: values.legalMiddleName || null })
      await onSaved(saved.completedSteps)
    }),
  )

  return (
    <StepShell title="Your details" onSubmit={() => void onSubmit()} onBack={onBack} pending={isSubmitting} rootError={errors.root?.message}>
      {fields.map(({ name, label, ...rest }) => (
        <TextField key={name} id={`portal-${name}`} label={label} error={errors[name]?.message} registration={form.register(name)} {...rest} />
      ))}
    </StepShell>
  )
}
