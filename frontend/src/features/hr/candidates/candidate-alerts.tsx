import { Link } from '@tanstack/react-router'
import { Alert } from '@/components/ui/alert'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { healthQuestions } from '@/features/hr/shared/onboarding-labels'
import type { CandidateDetail } from './candidates-api'

/** "allergies and manual lifting", "a, b and c". */
const joinTopics = (topics: string[]) => (topics.length < 2 ? topics.join('') : `${topics.slice(0, -1).join(', ')} and ${topics.at(-1)}`)

/** What the admin should know before acting: health follow-ups, readiness to activate, the review note and the activation. */
export function CandidateAlerts({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  // The server decides what needs a follow-up (`needsFollowUp`); the page never recomputes it.
  const followUps = healthQuestions.filter(({ key }) => c.onboarding.health?.[key]?.needsFollowUp)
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
      {c.status === 'PendingReview' && followUps.length > 0 && (
        <Alert tone="warning" title={`${followUps.length} health ${followUps.length === 1 ? 'answer needs' : 'answers need'} follow-up`}>
          {`${joinTopics(followUps.map((question) => question.topic))}. Check them before you approve.`}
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
