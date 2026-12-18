import type { ReactNode } from 'react'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { NoAccessLabel } from '@/features/hr/shared/file-access'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { RevealToggle, ShowFailure } from '@/features/hr/shared/reveal-toggle'
import { useShown } from '@/features/hr/shared/use-shown'
import { isWithheld } from '@/features/hr/shared/withheld'
import { showCandidatePayRate } from './candidate-show-api'
import type { CandidateDetail } from './candidates-api'

const hiddenRate = '$••.•• per hour'

/** AC-22.20: the candidate record's own facts, label beside value. AC-41.3: the pay rate is hidden until Show. */
export function CandidateDetailsCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  const pay = useShown(() => showCandidatePayRate(c.id, 'Show'))
  let payRate: ReactNode = null
  if (isWithheld(c.withheld, 'Pay')) payRate = <NoAccessLabel />
  else if (c.payRateSet) {
    payRate = (
      <>
        <span className="flex flex-wrap items-center gap-x-2">
          {pay.values == null ? hiddenRate : `$${pay.values.toFixed(2)} per hour`}
          <RevealToggle what="pay rate" shown={pay} />
        </span>
        <ShowFailure shown={pay} />
      </>
    )
  }
  return (
    <Card aria-label="Candidate">
      <CardHeader title="Candidate" />
      <CardContent className="py-2">
        <dl>
          <Field layout="inline" label="Email">{c.email}</Field>
          <Field layout="inline" label="Job role">{c.positionTitle}</Field>
          <Field layout="inline" label="Pay rate">{payRate}</Field>
          <Field layout="inline" label="Start date">{c.startDate ? formatDate(c.startDate) : null}</Field>
          <Field layout="inline" label="Review before contract">{c.requireReviewBeforeContract ? 'Yes' : 'No'}</Field>
          <Field layout="inline" label="Created">{formatDateTime(c.createdAt)}</Field>
          <Field layout="inline" label="Link expires">{formatDateTime(c.tokenExpiresAt)}</Field>
        </dl>
      </CardContent>
    </Card>
  )
}
