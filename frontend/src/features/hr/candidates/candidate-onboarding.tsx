import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { OnboardingSummary } from '@/features/hr/shared/onboarding-summary'
import type { CandidateDetail } from './candidates-api'

/** AC-10.16: everything the candidate submitted, grouped like the wizard, with follow-ups and an expired visa highlighted. */
export function CandidateOnboarding({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <Card>
      <CardHeader title="Onboarding details" />
      <CardContent>
        <OnboardingSummary source={candidate} highlight />
      </CardContent>
    </Card>
  )
}
