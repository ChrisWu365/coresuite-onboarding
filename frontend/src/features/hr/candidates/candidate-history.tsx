import { correctedFields } from '@/features/hr/shared/correction-details'
import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { HistoryList } from '@/features/hr/shared/history-list'
import type { CandidateHistoryEntry } from './candidates-api'

const actionLabels: Record<string, string> = {
  Created: 'Candidate created',
  LinkRegenerated: 'Link regenerated',
  Submitted: 'Submitted by the candidate',
  ReviewRequested: 'Sent to HR for review',
  AgreementGenerated: 'Agreement generated',
  AgreementSigned: 'Agreement signed by the candidate',
  HsQuizPassed: 'H&S quiz passed',
  HsReadConfirmed: 'H&S document read confirmed',
  InductionSigned: 'H&S induction signed by the candidate',
  EmailRetried: 'Completion email retried',
  LinkResent: 'Link resent at the candidate request',
  // Rows written before the onboarding state machine keep their old action name.
  ReviewStarted: 'Review started',
  ChangesRequested: 'Changes requested',
  Approved: 'Approved',
  // History stored before closing replaced rejecting keeps the old action name.
  Rejected: 'Rejected',
  Closed: 'Candidate closed',
  InvitationCorrected: 'Details corrected',
  ContractCancelled: 'Agreement cancelled',
  DocumentUploaded: 'Document uploaded',
  DocumentReplaced: 'Document replaced',
  Activated: 'Worker activated',
  // Rows written by the removed interim conversion keep their old action name.
  ConvertedToEmployee: 'Converted to employee',
  StepSaved: 'Onboarding step saved by the candidate',
}

// The step names the backend writes as the reason of a StepSaved row (`OnboardingStep`); never any value.
const stepLabels: Record<string, string> = {
  Identity: 'Identity',
  RightToWork: 'Right to work',
  TaxAndBank: 'Tax and bank',
  Health: 'Health declarations',
}

// What `reason` means depends on the action (see the audit log): free text for review decisions,
// the document type code for uploads, the step name for a saved onboarding step, and the new employee id for the activation.
function detail(entry: CandidateHistoryEntry): string | null {
  if (!entry.reason) return null
  switch (entry.action) {
    case 'DocumentUploaded':
    case 'DocumentReplaced':
      return `Document type: ${documentTypeLabelByCode(entry.reason)}`
    case 'StepSaved':
      return `Step: ${stepLabels[entry.reason] ?? entry.reason}`
    case 'EmailRetried':
      return `Job: ${entry.reason}`
    case 'InvitationCorrected':
      return correctedFields(entry.reason)
    case 'Activated':
    case 'ConvertedToEmployee':
      return `Employee ID: ${entry.reason}`
    default:
      return `Reason: ${entry.reason}`
  }
}

export function CandidateHistory({ history }: Readonly<{ history: CandidateHistoryEntry[] }>) {
  return <HistoryList history={history} actionLabel={(action) => actionLabels[action] ?? action} detail={detail} />
}
