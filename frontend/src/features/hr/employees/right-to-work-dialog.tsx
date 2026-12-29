import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { permissionDeniedMessage } from '@/api/api-field-error'
import { EmployeeApiError } from '@/api/employee-api-error'
import { dashboardQueryKey, employeesQueryKey } from '@/api/query-keys'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { nzToday } from '@/features/hr/shared/nz-today'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { useShown } from '@/features/hr/shared/use-shown'
import { isVisaStatus } from '@/features/hr/shared/visa-date'
import { WorkRightsStatusField } from '@/features/hr/shared/work-rights-status-field'
import { showEmployeePersonal } from './employee-show-api'
import { updateRightToWork, type EmployeeDetail } from './employees-api'
import { rightToWorkFormSchema, type RightToWorkFormValues } from './right-to-work-schema'

type Props = Readonly<{
  employee: EmployeeDetail
  onClose: () => void
  /** `409`: the employee was changed meanwhile; the page behind shows the message. */
  onClash: () => void
}>

type Failure = Readonly<{ title: string; text: string }>
const refusal: Failure = { title: permissionDeniedMessage, text: 'Nothing was changed.' }
const failed: Failure = { title: 'This did not work', text: 'Nothing was changed. Try again.' }

type Opened = Readonly<{ version: EmployeeDetail['version']; status: RightToWorkFormValues['workRightsStatus']; hasDate: boolean }>

const hint = 'For an interim visa, enter the latest day it can last. It can end earlier, so check again when Immigration New Zealand has decided.'

/**
 * AC-56.1 to 56.6: corrects the status and, for a visa, the expiry date. A stored date is asked from the server first (logged as
 * "Edit right to work"); until it is there nothing can be saved, so it is never removed unseen.
 */
export function RightToWorkDialog({ employee, onClose, onClash }: Props) {
  const queryClient = useQueryClient()
  // Read once, when the dialog opens: a refetch behind it must not turn an old form into a save of the new version (AC-56.9).
  const [opened] = useState<Opened>(() => ({
    version: employee.version,
    status: employee.payroll?.workRightsStatus ?? '',
    hasDate: !!employee.payroll?.visaExpiryMasked,
  }))
  const stored = useShown(async () => (await showEmployeePersonal(employee.id, 'RightToWork', 'EditRightToWork')).rightToWork, {
    onOpen: opened.hasDate,
  })
  const ready = !opened.hasDate || stored.status === 'shown'
  const initial: RightToWorkFormValues = { workRightsStatus: opened.status, visaExpiryDate: stored.values?.visaExpiryDate ?? '' }

  const form = useForm<RightToWorkFormValues>({
    resolver: zodResolver(rightToWorkFormSchema(initial)),
    defaultValues: initial,
    // Starts the form again from the loaded date; deep-equal values change nothing.
    values: initial,
  })
  const { errors, isSubmitting, isDirty } = form.formState
  const [status, date] = useWatch({ control: form.control, name: ['workRightsStatus', 'visaExpiryDate'] })
  // The server's form-level refusal, told in the two lines of the prototype.
  const failure = errors.root && (errors.root.message === permissionDeniedMessage ? refusal : failed)
  const needsDate = isVisaStatus(status)
  const passed = needsDate && isIsoDate(date) && date < nzToday() && !errors.visaExpiryDate

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await updateRightToWork(employee.id, {
        // The schema has refused an empty status.
        workRightsStatus: values.workRightsStatus || null,
        visaExpiryDate: isVisaStatus(values.workRightsStatus) ? values.visaExpiryDate : null,
        version: opened.version,
      })
      await refresh()
      onClose()
    } catch (error) {
      await refused(error)
    }
  })

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: employeesQueryKey }),
      queryClient.invalidateQueries({ queryKey: dashboardQueryKey }),
    ])

  async function refused(error: unknown) {
    if (error instanceof EmployeeApiError && error.status === 409) {
      onClash()
      await refresh()
      return
    }
    showServerErrors(form, error, ['workRightsStatus', 'visaExpiryDate'])
  }

  return (
    <FormDialog
      title="Edit right to work"
      description={`What you checked for ${employee.fullName}. Keep a copy of the visa under Documents.`}
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={undefined}
      submitting={isSubmitting}
      notReady={!ready}
      changed={ready && isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      {!ready && stored.status !== 'failed' && (
        <p role="status" className="text-[13px] text-muted-foreground">
          Loading the visa expiry date…
        </p>
      )}
      {!ready && stored.status === 'failed' && (
        <Alert
          tone="danger"
          title="The visa expiry date could not be loaded."
          action={
            <Button type="button" variant="secondary" size="sm" onClick={stored.load}>
              Retry
            </Button>
          }
        >
          Saving is off until it loads, so the stored date is never lost.
        </Alert>
      )}
      {ready && (
        <>
          <WorkRightsStatusField
            id="right-to-work-status"
            error={errors.workRightsStatus?.message}
            registration={form.register('workRightsStatus')}
          />
          {needsDate && (
            <Field id="right-to-work-date" label="Visa expiry date" error={errors.visaExpiryDate?.message} hint={hint}>
              <Input
                id="right-to-work-date"
                type="date"
                aria-invalid={!!errors.visaExpiryDate}
                aria-describedby={errors.visaExpiryDate ? 'right-to-work-date-error right-to-work-date-hint' : 'right-to-work-date-hint'}
                {...form.register('visaExpiryDate')}
              />
            </Field>
          )}
          {passed && (
            <Alert tone="warning" title="This date has passed">
              The visa counts as expired.
            </Alert>
          )}
          {failure && (
            <Alert tone="danger" title={failure.title}>
              {failure.text}
            </Alert>
          )}
        </>
      )}
    </FormDialog>
  )
}
