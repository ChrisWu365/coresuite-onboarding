import { Link } from '@tanstack/react-router'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import type { EmployeeDetail } from './employees-api'

export function EmployeeDetailsCard({ employee: e }: Readonly<{ employee: EmployeeDetail }>) {
  return (
    <Card>
      <CardHeader title="Employee details" />
      <CardContent className="flex flex-col gap-4">
        <p className="text-sm">
          <Link to="/candidates/$candidateId" params={{ candidateId: e.candidateId }} className="font-medium text-accent hover:underline">
            View the candidate record
          </Link>
        </p>
        <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Field label="Email">{e.email || null}</Field>
          <Field label="Position">{e.positionTitle || null}</Field>
          <Field label="Start date">{e.startDate ? formatDate(e.startDate) : null}</Field>
          <Field label="Created">{formatDateTime(e.createdAt)}</Field>
          <Field label="Updated">{formatDateTime(e.updatedAt)}</Field>
          <Field label="Date of birth">{e.dateOfBirth ? formatDate(e.dateOfBirth) : null}</Field>
          <Field label="Phone">{e.phone || null}</Field>
          <Field label="Address">{e.address || null}</Field>
          <Field label="Emergency contact name">{e.emergencyContactName || null}</Field>
          <Field label="Emergency contact phone">{e.emergencyContactPhone || null}</Field>
          <Field label="Emergency contact relationship">{e.emergencyContactRelationship || null}</Field>
          {e.offboardingDate && <Field label="Offboarding date">{formatDate(e.offboardingDate)}</Field>}
          {e.endDate && <Field label="End date">{formatDate(e.endDate)}</Field>}
          {e.offboardingNotes && (
            <Field label="Offboarding notes">
              <span className="break-words whitespace-pre-wrap">{e.offboardingNotes}</span>
            </Field>
          )}
        </dl>
      </CardContent>
    </Card>
  )
}
