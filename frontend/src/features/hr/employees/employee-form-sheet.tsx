import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { EmployeeApiError } from '@/api/employee-api-error'
import { errorMessage } from '@/api/api-field-error'
import { employeesQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { employeeFields, employeeSchema, toDefaults, toRequest, type EmployeeValues } from './employee-schema'
import { updateEmployee, type EmployeeDetail } from './employees-api'

const fields: { name: keyof EmployeeValues; label: string; type?: string; maxLength?: number }[] = [
  { name: 'fullName', label: 'Full name', maxLength: 200 },
  { name: 'email', label: 'Email', type: 'email', maxLength: 320 },
  { name: 'positionTitle', label: 'Position title', maxLength: 200 },
  { name: 'startDate', label: 'Start date', type: 'date' },
  { name: 'dateOfBirth', label: 'Date of birth', type: 'date' },
  { name: 'phone', label: 'Phone', maxLength: 50 },
  { name: 'address', label: 'Address', maxLength: 500 },
  { name: 'emergencyContactName', label: 'Emergency contact name', maxLength: 200 },
  { name: 'emergencyContactPhone', label: 'Emergency contact phone', maxLength: 50 },
  { name: 'emergencyContactRelationship', label: 'Emergency contact relationship', maxLength: 100 },
]

type Props = Readonly<{ employee: EmployeeDetail; open: boolean; onClose: () => void }>

export function EmployeeFormSheet({ employee, open, onClose }: Props) {
  // Escape and the overlay must not close the sheet while the save is in flight.
  const [pending, setPending] = useState(false)
  return (
    <Sheet open={open} onOpenChange={(next) => !next && !pending && onClose()}>
      <SheetContent className="overflow-y-auto">
        <SheetHeader>
          <SheetTitle>Edit profile</SheetTitle>
          <SheetDescription>Saving replaces the profile. Clear an optional field to remove its value.</SheetDescription>
        </SheetHeader>
        <EmployeeForm employee={employee} onDone={onClose} onPending={setPending} />
      </SheetContent>
    </Sheet>
  )
}

type FormProps = Readonly<{ employee: EmployeeDetail; onDone: () => void; onPending: (pending: boolean) => void }>

function EmployeeForm({ employee, onDone, onPending }: FormProps) {
  const queryClient = useQueryClient()
  const form = useForm<EmployeeValues>({ resolver: zodResolver(employeeSchema), defaultValues: toDefaults(employee) })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    onPending(true)
    try {
      await updateEmployee(employee.id, toRequest(values))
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

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col overflow-y-auto">
      <div className="flex flex-col gap-4 px-4">
        {fields.map(({ name, label, type, maxLength }) => (
          <div key={name} className="flex flex-col gap-1.5">
            <Label htmlFor={`employee-${name}`}>{label}</Label>
            <Input
              id={`employee-${name}`}
              type={type}
              maxLength={maxLength}
              aria-invalid={!!errors[name]}
              aria-describedby={errors[name] ? `employee-${name}-error` : undefined}
              {...form.register(name)}
            />
            {errors[name] && (
              <p id={`employee-${name}-error`} role="alert" className="text-xs text-rose-700">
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
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Saving…' : 'Save changes'}
        </Button>
        <Button type="button" variant="outline" disabled={isSubmitting} onClick={onDone}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}
