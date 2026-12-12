import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import type { CandidateDetail } from './candidates-api'

/** AC-22.20: the candidate record's own facts, label beside value. */
export function CandidateDetailsCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <Card aria-label="Candidate">
      <CardHeader title="Candidate" />
      <CardContent className="py-2">
        <dl>
          <Field layout="inline" label="Email">{c.email}</Field>
          <Field layout="inline" label="Job role">{c.positionTitle}</Field>
          <Field layout="inline" label="Pay rate">{c.payRate == null ? null : `$${Number(c.payRate).toFixed(2)} per hour`}</Field>
          <Field layout="inline" label="Start date">{c.startDate ? formatDate(c.startDate) : null}</Field>
          <Field layout="inline" label="Review before contract">{c.requireReviewBeforeContract ? 'Yes' : 'No'}</Field>
          <Field layout="inline" label="Created">{formatDateTime(c.createdAt)}</Field>
          <Field layout="inline" label="Link expires">{formatDateTime(c.tokenExpiresAt)}</Field>
        </dl>
      </CardContent>
    </Card>
  )
}
