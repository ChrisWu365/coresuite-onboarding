import { Link } from '@tanstack/react-router'
import { Alert } from '@/components/ui/alert'
import { isWithheld } from '@/features/hr/shared/withheld'
import { joinTopics } from '@/features/hr/shared/join-topics'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { followUpPhrase, followUpQuestions } from '@/features/hr/shared/onboarding-labels'
import type { CandidateDetail } from './candidates-api'

/**
 * What the admin should know before acting: health follow-ups, readiness to activate, the review note and the activation.
 * AC-31.11: with the health group withheld there is no alert at all (the server sends no answers to count).
 * AC-28.3 / AC-28.6: while the health declarations are hidden the follow-up warning keeps its count but names no topics.
 */
export function CandidateAlerts({ candidate: c, healthShown }: Readonly<{ candidate: CandidateDetail; healthShown: boolean }>) {
  const followUps = followUpQuestions(c.onboarding.health)
  return (
    <>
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
      {c.previousEmployment && (
        <Alert
          tone="info"
          title={`Previously employed: ${c.previousEmployment.fullName}${c.previousEmployment.endDate ? `, until ${formatDate(c.previousEmployment.endDate)}` : ''}`}
          action={
            <Link to="/employees/$employeeId" params={{ employeeId: c.previousEmployment.id }} className="font-medium text-accent hover:underline">
              View previous record
            </Link>
          }
        />
      )}
      {c.reviewNote && <Alert tone="warning" role="note" title={`Review note: ${c.reviewNote}`} />}
      {c.status === 'PendingReview' && !isWithheld(c.withheld, 'Health') && followUps.length > 0 && (
        <Alert tone="warning" title={`${followUps.length} health ${followUpPhrase(followUps.length)} follow-up`}>
          {healthShown ? `${joinTopics(followUps.map((question) => question.topic))}. Check them before you approve.` : 'Check them before you approve.'}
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
