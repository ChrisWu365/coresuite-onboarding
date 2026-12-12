import { Link } from '@tanstack/react-router'
import { Alert } from '@/components/ui/alert'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import type { CandidateDetail } from './candidates-api'

export function CandidateDetailsCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <Card>
      <CardHeader title="Candidate details" />
      <CardContent className="flex flex-col gap-4">
        {c.convertedEmployeeId && (
          <Alert
            tone="info"
            title="This worker was activated and is now an employee. The candidate record can no longer be changed here."
            action={
              <Link to="/employees/$employeeId" params={{ employeeId: c.convertedEmployeeId }} className="font-medium text-accent hover:underline">
                View employee
              </Link>
            }
          />
        )}
        {c.reviewNote && <Alert tone="warning" role="note" title={`Review note: ${c.reviewNote}`} />}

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
      </CardContent>
    </Card>
  )
}
