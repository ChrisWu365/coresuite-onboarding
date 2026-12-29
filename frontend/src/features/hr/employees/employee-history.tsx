import { lastDayDetail } from '@/features/hr/shared/correction-details'
import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { HistoryList } from '@/features/hr/shared/history-list'
import type { EmployeeHistoryEntry } from './employees-api'

const actionLabels: Record<string, string> = {
  ProfileUpdated: 'Profile updated',
  RightToWorkUpdated: 'Right to work updated',
  DocumentUploaded: 'Document uploaded',
  SiteAssigned: 'Assigned to a site',
  SiteAssignmentEnded: 'Site assignment ended',
  EmployeeActivated: 'Activated as an employee',
  EmployeeImported: 'Imported from a spreadsheet',
  OffboardingStarted: 'Offboarding started',
  OffboardingCancelled: 'Offboarding cancelled',
  OffboardingDateChanged: 'Last day changed',
  OffboardingCompleted: 'Offboarding completed',
  HsAssigned: 'H&S document assigned',
  HsAcknowledged: 'H&S document acknowledged',
  HsLinkRegenerated: 'New H&S link made',
  HsLinkEmailQueued: 'H&S link email queued',
  HsLinkEmailRetried: 'H&S link email retried',
  HsLinkEmailCancelled: 'H&S link email cancelled',
}

// `reason` holds the document type code for uploads and the site name for assignments.
function detail(entry: EmployeeHistoryEntry): string | null {
  if (!entry.reason) return null
  switch (entry.action) {
    case 'EmployeeImported':
      return entry.reason // a whole sentence: what was not on record
    case 'RightToWorkUpdated':
      return `Changed: ${entry.reason}` // field names only (AC-56.7)
    case 'DocumentUploaded':
      return `Document type: ${documentTypeLabelByCode(entry.reason)}`
    case 'OffboardingStarted':
    case 'OffboardingCancelled':
    case 'OffboardingDateChanged':
      return lastDayDetail(entry.action, entry.reason)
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
