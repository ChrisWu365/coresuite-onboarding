import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { HistoryList } from '@/features/hr/shared/history-list'
import type { EmployeeHistoryEntry } from './employees-api'

const actionLabels: Record<string, string> = {
  ProfileUpdated: 'Profile updated',
  DocumentUploaded: 'Document uploaded',
  SiteAssigned: 'Assigned to a site',
  SiteAssignmentEnded: 'Site assignment ended',
}

// `reason` holds the document type code for uploads and the site name for assignments.
function detail(entry: EmployeeHistoryEntry): string | null {
  if (!entry.reason) return null
  switch (entry.action) {
    case 'DocumentUploaded':
      return `Document type: ${documentTypeLabelByCode(entry.reason)}`
    case 'SiteAssigned':
    case 'SiteAssignmentEnded':
      return `Site: ${entry.reason}`
    default:
      return `Reason: ${entry.reason}`
  }
}

/** Oldest first, as the server returns it. */
export function EmployeeHistory({ history }: Readonly<{ history: EmployeeHistoryEntry[] }>) {
  return <HistoryList history={history} actionLabel={(action) => actionLabels[action] ?? action} detail={detail} />
}
