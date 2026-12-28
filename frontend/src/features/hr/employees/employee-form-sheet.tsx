import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { EmployeeApiError } from '@/api/employee-api-error'
import { errorMessage } from '@/api/api-field-error'
import { employeesQueryKey } from '@/api/query-keys'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { FormSection } from '@/components/ui/form-section'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useCan } from '@/components/layout/use-can'
import { useShown } from '@/features/hr/shared/use-shown'
import { isWithheld, NoAccess } from '@/features/hr/shared/withheld'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { useReportUnsaved, useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { employeeFields, employeeSchema, lockedEmailSchema, toDefaults, toRequest, type EmployeeValues } from './employee-schema'
import { showEmployeePersonal } from './employee-show-api'
import { updateEmployee, type EmployeeDetail } from './employees-api'

type FieldSpec = { name: keyof EmployeeValues; label: string; type?: string; maxLength?: number }

// AC-22.11: the ten fields in three sections; optional labels say so, required ones carry no marker.
const sections: { title: string; fields: FieldSpec[] }[] = [
  {
    title: 'Employment',
    fields: [
      { name: 'fullName', label: 'Full name', maxLength: 200 },
      { name: 'email', label: 'Email', type: 'email', maxLength: 320 },
      { name: 'positionTitle', label: 'Position title', maxLength: 200 },
      { name: 'startDate', label: 'Start date (optional)', type: 'date' },
    ],
  },
  {
    title: 'Personal details',
    fields: [
      { name: 'dateOfBirth', label: 'Date of birth (optional)', type: 'date' },
      { name: 'phone', label: 'Phone (optional)', maxLength: 50 },
      { name: 'address', label: 'Address (optional)', maxLength: 500 },
    ],
  },
  {
    title: 'Emergency contact',
    fields: [
      { name: 'emergencyContactName', label: 'Name (optional)', maxLength: 200 },
      { name: 'emergencyContactPhone', label: 'Phone (optional)', maxLength: 50 },
      { name: 'emergencyContactRelationship', label: 'Relationship (optional)', maxLength: 100 },
    ],
  },
]

type Props = Readonly<{ employee: EmployeeDetail; open: boolean; onClose: () => void }>

export function EmployeeFormSheet({ employee, open, onClose }: Props) {
  // Escape and the overlay must not close the sheet while the save is in flight.
  const [pending, setPending] = useState(false)
  const form = useUnsavedForm()
  const close = () => form.requestClose(onClose)
  return (
    <Sheet open={open} onOpenChange={(next) => !next && !pending && close()}>
      <SheetContent className="overflow-y-auto data-[side=right]:sm:max-w-[560px]">
        <SheetHeader>
          <SheetTitle>Edit profile</SheetTitle>
          <SheetDescription>Saving replaces the profile. Clear an optional field to remove its value.</SheetDescription>
        </SheetHeader>
        <EmployeeForm guard={form} employee={employee} onDone={onClose} onCancel={close} onPending={setPending} />
      </SheetContent>
    </Sheet>
  )
}

type FormProps = Readonly<{
  guard: Readonly<{ id: symbol }>
  employee: EmployeeDetail
  /** After a save: closes without asking. */
  onDone: () => void
  onCancel: () => void
  onPending: (pending: boolean) => void
}>

/**
 * AC-41.4: opening the form shows date of birth and address, so it asks the server for them (logged as "Edit profile") before it shows any field.
 * While they load, or when they could not be loaded, Save is off, so a missing value never erases a stored one.
 */
function EmployeeForm({ guard, employee, onDone, onCancel, onPending }: FormProps) {
  // AC-31.19: without `sensitive_data.read` the server sends no date of birth or address; the form leaves them out and saving keeps the stored values.
  // Decided once, when the form opens, together with the defaults: a refetch while it is open must not turn "not offered" into empty values to save.
  const [personalWithheld] = useState(() => isWithheld(employee.withheld, 'Personal'))
  const personal = useShown(async () => (await showEmployeePersonal(employee.id, 'PersonalDetails', 'EditProfile')).personalDetails, { onOpen: !personalWithheld })
  if (!personalWithheld && personal.status !== 'shown') {
    return (
      <div className="flex flex-1 flex-col">
        <div className="flex flex-col gap-3 px-4">
          {personal.status === 'failed' ? (
            <Alert
              tone="danger"
              title="Date of birth and address could not be loaded."
              action={
                <Button type="button" variant="secondary" size="sm" onClick={personal.load}>
                  Retry
                </Button>
              }
            >
              Saving is off until they load, so the stored values are never erased.
            </Alert>
          ) : (
            <p role="status" className="text-[13px] text-muted-foreground">
              Loading date of birth and address…
            </p>
          )}
        </div>
        <SheetFooter>
          <Button type="button" disabled>
            Save changes
          </Button>
          <Button type="button" variant="secondary" onClick={onCancel}>
            Cancel
          </Button>
        </SheetFooter>
      </div>
    )
  }
  const defaults = toDefaults(employee, personal.values)
  return <EmployeeFormBody guard={guard} employee={employee} defaults={defaults} personalWithheld={personalWithheld} onDone={onDone} onCancel={onCancel} onPending={onPending} />
}

function EmployeeFormBody({ guard, employee, defaults, personalWithheld, onDone, onCancel, onPending }: FormProps & Readonly<{ defaults: EmployeeValues; personalWithheld: boolean }>) {
  const queryClient = useQueryClient()
  // AC-35.18: an unsent contract goes to this address, so changing it needs both; the stored one is still sent.
  const mayChangeEmail = useCan('pay.read', 'sensitive_data.read')
  const schema = mayChangeEmail ? employeeSchema : lockedEmailSchema
  const form = useForm<EmployeeValues>({ resolver: zodResolver(schema), defaultValues: defaults })
  const { errors, isSubmitting, isDirty } = form.formState
  useReportUnsaved(guard, isDirty)
  const onSubmit = form.handleSubmit(async (values) => {
    onPending(true)
    try {
      await updateEmployee(employee.id, toRequest(values, personalWithheld))
      await queryClient.invalidateQueries({ queryKey: employeesQueryKey })
      onPending(false)
      onDone()
    } catch (error) {
      const fieldErrors = error instanceof EmployeeApiError ? error.fieldErrors : {}
      const rejected = employeeFields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) form.setError(field, { message: fieldErrors[field]![0] })
      if (rejected.length === 0) form.setError('root', { message: errorMessage(error) })
      onPending(false)
    }
  })

  const emailReasonId = (name: string) => (name === 'email' && !mayChangeEmail ? 'employee-email-reason' : undefined)

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col overflow-y-auto">
      <div className="flex flex-col gap-5 px-4">
        {errors.root && (
          <p role="alert" className="text-sm text-danger">
            {errors.root.message}
          </p>
        )}
        {sections.map(({ title, fields }) => (
          <FormSection key={title} title={title}>
            {fields.filter(({ name }) => !(personalWithheld && (name === 'dateOfBirth' || name === 'address'))).map(({ name, label, type, maxLength }) => (
              <div key={name} className="flex flex-col gap-1.5">
                <Label htmlFor={`employee-${name}`}>{label}</Label>
                <Input
                  id={`employee-${name}`}
                  type={type}
                  maxLength={maxLength}
                  aria-invalid={!!errors[name]}
                  aria-describedby={errors[name] ? `employee-${name}-error` : emailReasonId(name)}
                  readOnly={name === 'email' && !mayChangeEmail}
                  className="read-only:bg-subtle"
                  {...form.register(name)}
                />
                {name === 'email' && !mayChangeEmail && (
                  <p id="employee-email-reason" className="text-xs text-muted-foreground">
                    Changing the email address needs access to pay rates and personal details, because contracts are sent there.
                  </p>
                )}
                {errors[name] && (
                  <p id={`employee-${name}-error`} role="alert" className="text-xs text-danger">
                    {errors[name].message}
                  </p>
                )}
              </div>
            ))}
            {personalWithheld && title === 'Personal details' && <NoAccess label="Date of birth and address" hint="Saving keeps the stored values." />}
          </FormSection>
        ))}
        {isSubmitting && (
          <p role="status" className="text-[13px] text-body">
            Saving the profile…
          </p>
        )}
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Saving…' : 'Save changes'}
        </Button>
        <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onCancel}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}
