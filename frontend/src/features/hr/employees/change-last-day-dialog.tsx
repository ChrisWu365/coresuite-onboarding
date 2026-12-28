import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { TextField } from '@/features/hr/shared/text-field'
import { changeLastDay, type EmployeeDetail } from './employees-api'

const schema = z.object({
  offboardingDate: z.string().min(1, 'Enter the last day.').refine((value) => !value || isIsoDate(value), 'Enter a valid date.'),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{
  employee: EmployeeDetail
  onDone: () => void
  onConflict: (message: string) => void
  onClose: () => void
}>

export function ChangeLastDayDialog({ employee, onDone, onConflict, onClose }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { offboardingDate: employee.offboardingDate ?? '' } })
  const { errors, isSubmitting, isDirty } = form.formState

  const onSubmit = form.handleSubmit(async ({ offboardingDate }) => {
    try {
      await changeLastDay(employee.id, offboardingDate)
      onDone()
    } catch (error) {
      if (error instanceof ApiFieldError && error.status === 409) {
        onConflict(errorMessage(error))
        return
      }
      showServerErrors(form, error, ['offboardingDate'])
    }
  })

  return (
    <FormDialog
      title="Change last day"
      description="Site assignments end when the offboarding is completed, on the last day saved here."
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <TextField id="last-day" label="Last day" type="date" error={errors.offboardingDate?.message} registration={form.register('offboardingDate')} />
    </FormDialog>
  )
}
