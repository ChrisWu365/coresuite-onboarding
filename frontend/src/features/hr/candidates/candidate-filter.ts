import { statusLabel } from '@/features/hr/shared/status-badge'
import type { CandidateListQuery, CandidatePage, CandidateStatus } from './candidates-api'

export type CandidateTab = 'in-progress' | 'needs-you' | 'waiting' | 'finished'
export const candidateTabs: readonly CandidateTab[] = ['in-progress', 'needs-you', 'waiting', 'finished']

/** What the list's URL asks for. A named filter replaces the tabs: the task first, then the status, then the tab (AC-47.7). */
export type CandidateView = Readonly<{ task?: 'link-expired'; status?: CandidateStatus; tab?: Exclude<CandidateTab, 'in-progress'> }>

/** The name of the filter that takes the place of the tabs, or undefined when the tabs show. */
export function focusName({ task, status }: CandidateView): string | undefined {
  if (task) return 'Onboarding link expired'
  return status ? statusLabel('candidate', status) : undefined
}

/** The API's name of each tab, and which of its counts belongs to it. */
export const tabApi = {
  'in-progress': { tab: 'InProgress', count: 'inProgress' },
  'needs-you': { tab: 'NeedsYou', count: 'needsYou' },
  waiting: { tab: 'WaitingOnCandidate', count: 'waitingOnCandidate' },
  finished: { tab: 'Finished', count: 'finished' },
} as const satisfies Record<CandidateTab, { tab: CandidateListQuery['tab']; count: keyof CandidatePage['counts'] }>

/** The one filter a view asks the server for (AC-47.12: the server decides stage and expiry). */
export function viewQuery({ task, status, tab }: CandidateView): CandidateListQuery {
  if (task) return { linkExpired: true }
  return status ? { status } : { tab: tabApi[tab ?? 'in-progress'].tab }
}
