import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { HistoryList } from '@/features/hr/shared/history-list'
import type { CandidateHistoryEntry } from './candidates-api'

const actionLabels: Record<string, string> = {
  Created: 'Candidate created',
  LinkRegenerated: 'Link regenerated',
  Submitted: 'Submitted by the candidate',
  ReviewStarted: 'Review started',
  ChangesRequested: 'Changes requested',
  Approved: 'Approved',
  Rejected: 'Rejected',
  DocumentUploaded: 'Document uploaded',
  DocumentReplaced: 'Document replaced',
  ConvertedToEmployee: 'Converted to employee',
}

// What `reason` means depends on the action (see the audit log): free text for review decisions,
// the document type code for uploads, and the new employee id for the conversion.
function detail(entry: CandidateHistoryEntry): string | null {
  if (!entry.reason) return null
  switch (entry.action) {
    case 'DocumentUploaded':
    case 'DocumentReplaced':
      return `Document type: ${documentTypeLabelByCode(entry.reason)}`
    case 'ConvertedToEmployee':
      return `Employee ID: ${entry.reason}`
    default:
      return `Reason: ${entry.reason}`
  }
}

export function CandidateHistory({ history }: Readonly<{ history: CandidateHistoryEntry[] }>) {
  return <HistoryList history={history} actionLabel={(action) => actionLabels[action] ?? action} detail={detail} />
}
