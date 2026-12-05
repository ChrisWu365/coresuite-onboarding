import { Link } from '@tanstack/react-router'
import { Pencil } from 'lucide-react'
import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { ActivateEmployee } from './activate-employee'
import { OffboardingActions } from './offboarding-actions'
import { LifecycleStatusBadge } from './lifecycle-status-badge'
import type { EmployeeDetail } from './employees-api'

function Field({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="text-xs font-medium text-slate-500">{label}</dt>
      <dd className="text-sm break-words">
        {children === null || children === '' ? (
          <span className="text-slate-400">Not provided</span>
        ) : (
          children
        )}
      </dd>
    </div>
  )
}

type Props = Readonly<{ employee: EmployeeDetail; onEdit: () => void }>

export function EmployeeDetailsCard({ employee: e, onEdit }: Props) {
  return (
    <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="text-lg font-semibold">{e.fullName}</h1>
        <LifecycleStatusBadge status={e.lifecycleStatus} />
        <div className="ml-auto flex items-center gap-2">
          <ActivateEmployee employee={e} />
          <OffboardingActions employee={e} />
          <Button variant="outline" size="sm" onClick={onEdit}>
            <Pencil className="size-4" />
            Edit profile
          </Button>
        </div>
      </div>
      <p className="text-sm text-slate-600">
        <Link to="/candidates/$candidateId" params={{ candidateId: e.candidateId }} className="text-indigo-600">
          View the candidate record
        </Link>
      </p>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <Field label="Email">{e.email}</Field>
        <Field label="Position">{e.positionTitle}</Field>
        <Field label="Start date">{e.startDate ? formatDate(e.startDate) : null}</Field>
        <Field label="Created">{formatDateTime(e.createdAt)}</Field>
        <Field label="Updated">{formatDateTime(e.updatedAt)}</Field>
        <Field label="Date of birth">{e.dateOfBirth ? formatDate(e.dateOfBirth) : null}</Field>
        <Field label="Phone">{e.phone}</Field>
        <Field label="Address">{e.address}</Field>
        <Field label="Emergency contact name">{e.emergencyContactName}</Field>
        <Field label="Emergency contact phone">{e.emergencyContactPhone}</Field>
        <Field label="Emergency contact relationship">{e.emergencyContactRelationship}</Field>
        {e.offboardingDate && <Field label="Offboarding date">{formatDate(e.offboardingDate)}</Field>}
        {e.endDate && <Field label="End date">{formatDate(e.endDate)}</Field>}
        {e.offboardingNotes && (
          <Field label="Offboarding notes">
            <span className="whitespace-pre-wrap break-words">{e.offboardingNotes}</span>
          </Field>
        )}
      </dl>
    </section>
  )
}
