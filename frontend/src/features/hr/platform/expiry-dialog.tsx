import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { Field } from '@/features/hr/shared/text-field'
import { showFailure, type DialogProps } from './dialog-props'
import { changeCompanyExpiry } from './platform-api'

const schema = z
  .object({ expiresOn: z.string(), noEnd: z.boolean() })
  .superRefine((value, context) => {
    if (value.noEnd) return
    if (!value.expiresOn) context.addIssue({ code: 'custom', path: ['expiresOn'], message: 'Enter the last day, or choose No end date.' })
    else if (!isIsoDate(value.expiresOn)) context.addIssue({ code: 'custom', path: ['expiresOn'], message: 'Enter a valid date.' })
  })
type Values = z.infer<typeof schema>

/** AC-34.12: the last day with access in New Zealand time, or none. A day before today is refused by the server under `expiresOn`; today is allowed. */
export function ExpiryDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { expiresOn: company.expiresOn ?? '', noEnd: !company.expiresOn } })
  const { errors, isSubmitting, isDirty } = form.formState
  const noEnd = useWatch({ control: form.control, name: 'noEnd' })

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      onDone(await changeCompanyExpiry(company.id, values.noEnd ? null : values.expiresOn, company.version))
    } catch (error) {
      showFailure(form, error, ['expiresOn'], onStale)
    }
  })

  return (
    <FormDialog
      title="Change last day"
      description={`Members of ${company.name} can work until the end of this day. Changing it applies at once.`}
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <Field id="expiry-day" label="Last day with access" hint={noEnd ? 'No end date: access does not end.' : 'New Zealand time. Access ends at the end of this day.'} error={errors.expiresOn?.message}>
        <Input id="expiry-day" type="date" disabled={noEnd} aria-invalid={!!errors.expiresOn} aria-describedby={errors.expiresOn ? 'expiry-day-error' : undefined} {...form.register('expiresOn')} />
      </Field>
      <Label htmlFor="expiry-none" className="font-normal">
        <input id="expiry-none" type="checkbox" className="size-4 accent-accent" {...form.register('noEnd')} />
        No end date
      </Label>
    </FormDialog>
  )
}
