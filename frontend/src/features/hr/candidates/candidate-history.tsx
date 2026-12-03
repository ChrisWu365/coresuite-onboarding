import { formatDateTime } from '@/features/hr/sites/format-date-time'
import type { CandidateHistoryEntry } from './candidates-api'
import { documentTypeLabelByCode } from './document-types'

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

type ListProps = Readonly<{
  history: CandidateHistoryEntry[]
  actionLabel: (action: string) => string
  detail: (entry: CandidateHistoryEntry) => string | null
}>

/** Oldest first, as the server returns it. Shared by the candidate and employee pages (same entry shape). */
export function HistoryList({ history, actionLabel, detail }: ListProps) {
  return (
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">History</h2>
      {history.length === 0 ? (
        <p className="text-sm text-slate-600">No history yet.</p>
      ) : (
        <ol aria-label="History" className="flex flex-col gap-3">
          {history.map((entry, index) => (
            <li key={`${index}-${entry.occurredAt}-${entry.action}`} className="flex flex-col gap-0.5 text-sm">
              <span className="font-medium">{actionLabel(entry.action)}</span>
              {detail(entry) && <span className="text-slate-600">{detail(entry)}</span>}
              <span className="text-xs text-slate-500">{formatDateTime(entry.occurredAt)}</span>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

export function CandidateHistory({ history }: Readonly<{ history: CandidateHistoryEntry[] }>) {
  return <HistoryList history={history} actionLabel={(action) => actionLabels[action] ?? action} detail={detail} />
}
