import { Link } from '@tanstack/react-router'
import { Alert } from '@/components/ui/alert'
import { isWithheld } from '@/features/hr/shared/withheld'
import { joinTopics } from '@/features/hr/shared/join-topics'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { followUpPhrase, followUpQuestions } from '@/features/hr/shared/onboarding-labels'
import type { Shown } from '@/features/hr/shared/use-shown'
import type { HealthDetail } from './candidate-show-api'
import type { CandidateDetail } from './candidates-api'
import { closingText } from './closing-labels'

/** The one reason kept on the record: why it was closed (AC-46.6) or what the candidate was asked to change (AC-46.22). Submitting clears it. */
function ReviewNoteAlert({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { status, reviewNote: note, closing } = candidate
  if (status === 'Closed') {
    // AC-46.12: closed after signing, the note belongs to the recorded outcome.
    return (
      <Alert tone="info" title="This candidate is closed">
        {closing ? closingText(closing, note) : note && `Reason: ${note}`}
      </Alert>
    )
  }
  if (status !== 'Invited' || !note) return null
  return <Alert tone="info" title="Changes requested">{`Reason: ${note}`}</Alert>
}

/**
 * What the admin should know before acting: health follow-ups, readiness to activate, the review note and the activation.
 * AC-31.11: with the health group withheld there is no alert at all (the server sends no answers to count).
 * AC-28.3 / AC-41.1: while the health declarations are hidden the follow-up warning keeps the server's count but names no topics.
 */
export function CandidateAlerts({ candidate: c, health }: Readonly<{ candidate: CandidateDetail; health: Shown<HealthDetail | null> }>) {
  const count = Number(c.onboarding.healthFollowUpCount ?? 0)
  const topics = followUpQuestions(health.values ?? null).map((question) => question.topic)
  return (
    <>
      {c.convertedEmployeeId && (
        <Alert
          tone="info"
          title="This worker was activated and is now an employee. The candidate record can no longer be changed here."
          action={
            <Link to="/app/employees/$employeeId" params={{ employeeId: c.convertedEmployeeId }} className="font-medium text-accent hover:underline">
              View employee
            </Link>
          }
        />
      )}
      {c.previousEmployment && (
        <Alert
          tone="info"
          title={`Previously employed: ${c.previousEmployment.fullName}${c.previousEmployment.endDate ? `, until ${formatDate(c.previousEmployment.endDate)}` : ''}`}
          action={
            <Link to="/app/employees/$employeeId" params={{ employeeId: c.previousEmployment.id }} className="font-medium text-accent hover:underline">
              View previous record
            </Link>
          }
        />
      )}
      <ReviewNoteAlert candidate={c} />
      {c.status === 'PendingReview' && !isWithheld(c.withheld, 'Health') && count > 0 && (
        <Alert tone="warning" title={`${count} health ${followUpPhrase(count)} follow-up`}>
          {topics.length > 0 ? `${joinTopics(topics)}. Check them before you approve.` : 'Check them before you approve.'}
        </Alert>
      )}
      {c.status === 'ReadyForActivation' && (
        <Alert tone="info" title="Ready to activate">
          The agreement and H&amp;S induction are signed. Activating creates the employee record and moves the documents across.
        </Alert>
      )}
    </>
  )
}
