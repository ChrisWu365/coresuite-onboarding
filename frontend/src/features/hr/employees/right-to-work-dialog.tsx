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
import { Label } from '@/components/ui/label'
import { NativeSelect } from '@/components/ui/native-select'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { nzToday } from '@/features/hr/shared/nz-today'
import { workRightsOptions } from '@/features/hr/shared/onboarding-labels'
import { useShown } from '@/features/hr/shared/use-shown'
import { isVisaStatus } from '@/features/hr/shared/visa-date'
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
  const [failure, setFailure] = useState<Failure>()
  const needsDate = isVisaStatus(status)
  const passed = needsDate && isIsoDate(date) && date < nzToday() && !errors.visaExpiryDate

  const onSubmit = form.handleSubmit(async (values) => {
    setFailure(undefined)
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
    const api = error instanceof EmployeeApiError ? error : undefined
    if (api?.status === 409) {
      onClash()
      await refresh()
      return
    }
    if (api?.permissionDenied) {
      setFailure(refusal)
      return
    }
    const fields = (['workRightsStatus', 'visaExpiryDate'] as const).filter((field) => api?.fieldErrors[field]?.[0])
    for (const field of fields) form.setError(field, { message: api!.fieldErrors[field]![0] })
    if (fields.length === 0) setFailure(failed)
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
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="right-to-work-status">Right to work status</Label>
            <NativeSelect
              id="right-to-work-status"
              aria-invalid={!!errors.workRightsStatus}
              aria-describedby={errors.workRightsStatus ? 'right-to-work-status-error' : undefined}
              {...form.register('workRightsStatus')}
            >
              <option value="">Choose…</option>
              {workRightsOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </NativeSelect>
            {errors.workRightsStatus && (
              <p id="right-to-work-status-error" role="alert" className="text-xs text-danger">
                {errors.workRightsStatus.message}
              </p>
            )}
          </div>
          {needsDate && (
            <div className="flex flex-col gap-1.5">
              <Label htmlFor="right-to-work-date">Visa expiry date</Label>
              <Input
                id="right-to-work-date"
                type="date"
                aria-invalid={!!errors.visaExpiryDate}
                aria-describedby={errors.visaExpiryDate ? 'right-to-work-date-error right-to-work-date-hint' : 'right-to-work-date-hint'}
                {...form.register('visaExpiryDate')}
              />
              {errors.visaExpiryDate && (
                <p id="right-to-work-date-error" role="alert" className="text-xs text-danger">
                  {errors.visaExpiryDate.message}
                </p>
              )}
              <p id="right-to-work-date-hint" className="text-xs text-muted-foreground">
                {hint}
              </p>
            </div>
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
