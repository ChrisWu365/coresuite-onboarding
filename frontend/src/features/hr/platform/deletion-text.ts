import { formatNzDate } from '@/features/hr/shared/format-date-time'
import type { DeletionReason, TenantListItem } from './platform-api'

// AC-60.1: the reason is chosen, never typed, so that no personal data gets into the proof.
export const deletionReasons: Record<DeletionReason, string> = {
  CompanyAsked: 'The company asked for it',
  ContractEnded: 'The contract ended',
  TrialEnded: 'The trial was not continued',
  CreatedByMistake: 'Made by mistake or for a test',
}

/** The waiting period (AC-60.4); the server decides, this only announces the day before the request. */
export const waitingDays = 90

/** The list's cell of a leaving company: a request on hold names no day (AC-60.22). */
export function deletionText(company: Pick<TenantListItem, 'deletionDueAt' | 'deletionOnHold'>) {
  if (company.deletionOnHold) return 'Deletion on hold'
  return company.deletionDueAt ? `Deleted on ${formatNzDate(company.deletionDueAt)}` : '–'
}
