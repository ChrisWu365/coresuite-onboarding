import { OnboardingSummary } from '@/features/hr/shared/onboarding-summary'
import type { CandidateDetail } from './candidates-api'

/** AC-10.16: everything the candidate submitted, grouped like the wizard, with follow-ups and an expired visa highlighted. */
export function CandidateOnboarding({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Onboarding details</h2>
      <OnboardingSummary source={candidate} highlight />
    </section>
  )
}
