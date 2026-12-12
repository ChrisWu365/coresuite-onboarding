import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { OnboardingSummary } from '@/features/hr/shared/onboarding-summary'
import type { CandidateDetail } from './candidates-api'

/** AC-10.16: everything the candidate submitted, grouped like the wizard, with follow-ups and an expired visa highlighted. */
export function CandidateOnboarding({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <Card>
      <CardHeader
        title="Onboarding details"
        actions={candidate.submittedAt && <span className="text-[13px] text-muted-foreground">Submitted {formatDateTime(candidate.submittedAt)}</span>}
      />
      <CardContent>
        <OnboardingSummary source={candidate} highlight />
      </CardContent>
    </Card>
  )
}
