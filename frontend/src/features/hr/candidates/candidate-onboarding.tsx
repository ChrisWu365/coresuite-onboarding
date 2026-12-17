import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { OnboardingSummary, type HealthReveal } from '@/features/hr/shared/onboarding-summary'
import type { CandidateDetail } from './candidates-api'

/**
 * AC-10.16: everything the candidate submitted, grouped like the wizard, with follow-ups and an expired visa highlighted.
 * AC-28: personal details are masked until Show; the health reveal state belongs to the page (the alert reads it).
 */
export function CandidateOnboarding({ candidate, healthReveal }: Readonly<{ candidate: CandidateDetail; healthReveal: HealthReveal }>) {
  return (
    <Card>
      <CardHeader
        title="Onboarding details"
        actions={candidate.submittedAt && <span className="text-[13px] text-muted-foreground">Submitted {formatDateTime(candidate.submittedAt)}</span>}
      />
      <CardContent>
        <OnboardingSummary source={candidate} highlight masked healthReveal={healthReveal} withheld={candidate.withheld} />
      </CardContent>
    </Card>
  )
}
