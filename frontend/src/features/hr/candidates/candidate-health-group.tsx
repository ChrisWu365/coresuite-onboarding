import { Badge } from '@/components/ui/badge'
import { Field } from '@/components/ui/field'
import { DetailGroup } from '@/features/hr/shared/detail-group'
import { followUpPhrase, healthQuestions } from '@/features/hr/shared/onboarding-labels'
import type { Shown } from '@/features/hr/shared/use-shown'
import type { CandidateDetail } from './candidates-api'
import type { HealthDetail } from './candidate-show-api'

/** AC-28.3 / AC-41.1: what the hidden health group says instead of the answers, from the server's count. */
function statusLine(c: CandidateDetail): string | null {
  if (!c.onboarding.healthProvided) return null
  const count = Number(c.onboarding.healthFollowUpCount ?? 0)
  return count === 0 ? 'Completed' : `Completed · ${count} ${followUpPhrase(count)} follow-up`
}

/** The health declarations: a status line until Show, then every answer with the follow-ups standing out (AC-41.2). `health` belongs to the page, because the follow-up alert reads it too. */
export function CandidateHealthGroup({ candidate: c, health, withheld }: Readonly<{ candidate: CandidateDetail; health: Shown<HealthDetail | null>; withheld: boolean }>) {
  const answers = health.values
  return (
    <DetailGroup title="Health declarations" what="health declarations" show={!withheld && c.onboarding.healthProvided ? health : undefined} noAccess={withheld}>
      {answers === undefined ? (
        <Field label="Status">{statusLine(c)}</Field>
      ) : (
        healthQuestions.map(({ key, label }) => {
          const answer = answers?.[key]
          const flagged = answer?.needsFollowUp
          return (
            <Field key={key} label={label}>
              {answer && (
                <span className={flagged ? 'block rounded-control border border-warning-border bg-warning-soft px-2 py-1' : undefined}>
                  {answer.yes ? 'Yes' : 'No'}
                  {flagged && (
                    <Badge tone="warning" className="ml-2">
                      Needs follow-up
                    </Badge>
                  )}
                  {answer.details && <span className="block text-body">{answer.details}</span>}
                </span>
              )}
            </Field>
          )
        })
      )}
    </DetailGroup>
  )
}
