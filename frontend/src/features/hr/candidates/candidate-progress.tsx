import { onboardingProgress, type ProgressStep } from './candidate-rules'
import type { CandidateDetail } from './candidates-api'

const barClass: Record<ProgressStep['state'], string> = {
  done: 'bg-success',
  current: 'bg-accent',
  upcoming: 'bg-border',
  skipped: 'bg-border',
}
const labelClass: Record<ProgressStep['state'], string> = {
  done: 'font-medium text-body',
  current: 'font-semibold text-foreground',
  upcoming: 'font-medium text-muted-foreground',
  skipped: 'font-medium text-muted-foreground',
}

/** AC-22.17: the seven onboarding steps; the one being waited on is the current step. Nothing for a Rejected candidate. */
export function CandidateProgress({ candidate }: Readonly<{ candidate: Pick<CandidateDetail, 'status' | 'requireReviewBeforeContract'> }>) {
  const steps = onboardingProgress(candidate.status, candidate.requireReviewBeforeContract)
  if (!steps) return null
  return (
    <ol aria-label="Onboarding progress" className="grid grid-cols-4 gap-x-1 gap-y-3 sm:grid-cols-7">
      {steps.map((step) => (
        <li key={step.label} aria-current={step.state === 'current' ? 'step' : undefined} className="flex min-w-0 flex-col gap-1.5">
          <span className={`h-1 rounded-sm ${barClass[step.state]}`} />
          <span className={`text-xs break-words ${labelClass[step.state]}`}>
            {step.state === 'done' && <span aria-hidden="true">✓ </span>}
            {step.label}
            {step.state === 'done' && <span className="sr-only"> (done)</span>}
          </span>
        </li>
      ))}
    </ol>
  )
}
