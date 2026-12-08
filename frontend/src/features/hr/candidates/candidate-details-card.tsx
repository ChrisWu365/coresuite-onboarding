import { Link } from '@tanstack/react-router'
import { DetailField as Field } from '@/features/hr/shared/detail-field'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { CandidateStatusBadge } from './candidate-status-badge'
import type { CandidateDetail } from './candidates-api'

export function CandidateDetailsCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="text-lg font-semibold">{c.fullName}</h1>
        <CandidateStatusBadge status={c.status} />
        {c.convertedEmployeeId && (
          <span className="inline-flex rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-xs font-medium text-emerald-700">
            Activated
          </span>
        )}
      </div>

      {c.convertedEmployeeId && (
        <p className="text-sm text-slate-600">
          This worker was activated and is now an employee. The candidate record can no longer be changed here.{' '}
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
        <Field label="Job role">{c.positionTitle}</Field>
        <Field label="Created">{formatDateTime(c.createdAt)}</Field>
        <Field label="Submitted">{c.submittedAt ? formatDateTime(c.submittedAt) : null}</Field>
        <Field label="Link expires">{formatDateTime(c.tokenExpiresAt)}</Field>
        <Field label="Pay rate">{c.payRate == null ? null : `$${Number(c.payRate).toFixed(2)} per hour`}</Field>
        <Field label="Start date">{c.startDate ? formatDate(c.startDate) : null}</Field>
        <Field label="Review before contract">{c.requireReviewBeforeContract ? 'Yes' : 'No'}</Field>
      </dl>
    </section>
  )
}
