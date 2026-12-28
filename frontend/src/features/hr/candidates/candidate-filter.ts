import { statusLabel } from '@/features/hr/shared/status-badge'
import type { Candidate, CandidateStatus } from './candidates-api'

export type CandidateTab = 'in-progress' | 'needs-you' | 'waiting' | 'finished'
export const candidateTabs: readonly CandidateTab[] = ['in-progress', 'needs-you', 'waiting', 'finished']

/** What the list's URL asks for. A named filter replaces the tabs: the task first, then the status, then the tab (AC-47.7). */
export type CandidateView = Readonly<{ task?: 'link-expired'; status?: CandidateStatus; tab?: Exclude<CandidateTab, 'in-progress'> }>

/** The name of the filter that takes the place of the tabs, or undefined when the tabs show. */
export function focusName({ task, status }: CandidateView): string | undefined {
  if (task) return 'Onboarding link expired'
  return status ? statusLabel('candidate', status) : undefined
}

// The server decides the stage and whether the link has expired (AC-47.12); nothing is worked out again here.
const inTab: Record<CandidateTab, (candidate: Candidate) => boolean> = {
  'in-progress': (c) => c.stage !== 'Finished',
  'needs-you': (c) => c.stage === 'NeedsYou',
  waiting: (c) => c.stage === 'WaitingOnCandidate',
  finished: (c) => c.stage === 'Finished',
}

function predicate({ task, status, tab }: CandidateView): (candidate: Candidate) => boolean {
  if (task) return (c) => c.linkExpired
  if (status) return (c) => c.status === status
  return inTab[tab ?? 'in-progress']
}

/**
 * Applies the search (name, email or position) to the one loaded list, then picks the rows of the view. The tab counts follow
 * the search, so a tab's number (and the heading's) is what choosing it would show.
 */
export function filterCandidates(candidates: readonly Candidate[], view: CandidateView, search: string) {
  const term = search.trim().toLowerCase()
  const found = term ? candidates.filter((c) => `${c.fullName}\n${c.email}\n${c.positionTitle}`.toLowerCase().includes(term)) : candidates
  const counts = Object.fromEntries(candidateTabs.map((tab) => [tab, found.filter(inTab[tab]).length])) as Record<CandidateTab, number>
  return { rows: found.filter(predicate(view)), counts }
}
