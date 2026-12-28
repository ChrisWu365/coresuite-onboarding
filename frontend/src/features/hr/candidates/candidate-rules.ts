import type { CandidateDetail, CandidateStatus } from './candidates-api'

type Subject = Pick<CandidateDetail, 'status' | 'convertedEmployeeId'>

// Mirrors the server state machine so the page offers only legal actions; the server stays the
// authority and answers 409 when the candidate changed in the meantime.
const uploadStatuses = new Set(['DetailsSubmitted', 'PendingReview', 'ContractReady', 'ReadyForActivation', 'Closed'])
// A signed candidate who lost the link can still reach the H&S induction, so the link can be regenerated until activation.
const regenerateStatuses = new Set<CandidateStatus>(['Invited', 'ContractReady', 'ContractSigned'])

// AC-46.14: before the agreement is signed a reason closes; after it (AC-46.7) an outcome is recorded.
const signedStatuses = new Set<CandidateStatus>(['ContractSigned', 'ReadyForActivation'])
const closeStatuses = new Set<CandidateStatus>(['Invited', 'PendingReview', 'ContractReady', ...signedStatuses])

export const canClose = (c: Subject) => closeStatuses.has(c.status)
export const closesWithOutcome = (c: Subject) => signedStatuses.has(c.status)
export const canCorrect = (c: Subject) => c.status === 'Invited'
export const canDecide = (c: Subject) => c.status === 'PendingReview'
export const canRegenerate = (c: Subject) => regenerateStatuses.has(c.status)
export const canUpload = (c: Subject) => uploadStatuses.has(c.status) && !c.convertedEmployeeId
// AC-17.2: only a finished onboarding (signed agreement and induction) is activated; a candidate with an employee is not offered it again.
export const canActivate = (c: Subject) => c.status === 'ReadyForActivation' && !c.convertedEmployeeId

// AC-22.13: what happens next, by status. `accent` marks work for the admin; the rest is waiting on someone else.
const nextSteps: Record<CandidateStatus, { label: string; accent: boolean }> = {
  Draft: { label: 'Not invited yet', accent: false },
  Invited: { label: 'Waiting for details', accent: false },
  DetailsSubmitted: { label: 'Processing', accent: false },
  PendingReview: { label: 'Review details', accent: true },
  ContractReady: { label: 'Waiting for signature', accent: false },
  ContractSigned: { label: 'Waiting for H&S induction', accent: false },
  ReadyForActivation: { label: 'Activate worker', accent: true },
  Active: { label: 'Done', accent: false },
  Closed: { label: 'Closed', accent: false },
}
// AC-47.13: the server says when the link has expired while the candidate still needs it.
export const nextStep = ({ status, linkExpired }: Readonly<{ status: CandidateStatus; linkExpired: boolean }>) =>
  linkExpired ? { label: 'Send a new link', accent: true } : nextSteps[status]

export type ProgressStep = Readonly<{ label: string; state: 'done' | 'current' | 'upcoming' | 'skipped' }>

const stepLabels = ['Invited', 'Details', 'Review', 'Agreement', 'Signed', 'Induction', 'Activated'] as const
const reviewStep = 2

/** The step each status is waiting on; 7 = every step done. DetailsSubmitted waits on the review, or on the agreement when no review is required. */
function currentStep(status: CandidateStatus, reviewRequired: boolean): number {
  switch (status) {
    case 'Draft':
      return 0
    case 'Invited':
      return 1
    case 'DetailsSubmitted':
      return reviewRequired ? reviewStep : 3
    case 'PendingReview':
      return reviewStep
    case 'ContractReady':
      return 4
    case 'ContractSigned':
      return 5
    case 'ReadyForActivation':
      return 6
    default:
      return stepLabels.length
  }
}

/** AC-22.17: the seven-step bar of a candidate, or null for a Closed one. A skipped review is never ticked. */
export function onboardingProgress(status: CandidateStatus, requireReviewBeforeContract: boolean): ProgressStep[] | null {
  if (status === 'Closed') return null
  const current = currentStep(status, requireReviewBeforeContract)
  return stepLabels.map((label, index): ProgressStep => {
    if (index === reviewStep && !requireReviewBeforeContract) return { label: 'Review skipped', state: 'skipped' }
    if (index < current) return { label, state: 'done' }
    return { label, state: index === current ? 'current' : 'upcoming' }
  })
}
