import { Link } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { CandidateStatusBadge } from './candidate-status-badge'
import type { CandidateDetail } from './candidates-api'

const dateFormatter = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', dateStyle: 'long' })

// A date of birth is a calendar date, not a moment: format it without any time-zone shift.
function formatDate(isoDate: string): string {
  return dateFormatter.format(new Date(`${isoDate}T00:00:00Z`))
}

function Field({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="text-xs font-medium text-slate-500">{label}</dt>
      <dd className="text-sm break-words">{children ?? <span className="text-slate-400">Not provided</span>}</dd>
    </div>
  )
}

export function CandidateDetailsCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="text-lg font-semibold">{c.fullName}</h1>
        <CandidateStatusBadge status={c.status} />
        {c.convertedEmployeeId && (
          <span className="inline-flex rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-xs font-medium text-emerald-700">
            Converted to employee
          </span>
        )}
      </div>

      {c.convertedEmployeeId && (
        <p className="text-sm text-slate-600">
          This candidate is now an employee. Their record can no longer be changed here.{' '}
          <Link to="/employees/$employeeId" params={{ employeeId: c.convertedEmployeeId }} className="text-indigo-600">
            View employee
          </Link>
        </p>
      )}
      {c.reviewNote && (
        <p role="note" className="rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-700">
          Review note: {c.reviewNote}
        </p>
      )}

      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <Field label="Email">{c.email}</Field>
        <Field label="Position">{c.positionTitle}</Field>
        <Field label="Created">{formatDateTime(c.createdAt)}</Field>
        <Field label="Submitted">{c.submittedAt ? formatDateTime(c.submittedAt) : null}</Field>
        <Field label="Link expires">{formatDateTime(c.tokenExpiresAt)}</Field>
        <Field label="Date of birth">{c.dateOfBirth ? formatDate(c.dateOfBirth) : null}</Field>
        <Field label="Phone">{c.phone}</Field>
        <Field label="Address">{c.address}</Field>
        <Field label="Emergency contact name">{c.emergencyContactName}</Field>
        <Field label="Emergency contact phone">{c.emergencyContactPhone}</Field>
        <Field label="Emergency contact relationship">{c.emergencyContactRelationship}</Field>
      </dl>
    </section>
  )
}
