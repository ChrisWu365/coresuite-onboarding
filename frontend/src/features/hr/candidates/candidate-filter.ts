import { candidateStatuses, type Candidate, type CandidateStatus } from './candidates-api'

type Criteria = Readonly<{ status: CandidateStatus | undefined; search: string }>
export type CandidateCounts = Record<(typeof candidateStatuses)[number] | 'all', number>

/**
 * Applies the search (name, email or position) to the one loaded list, then picks the tab's rows (`undefined` = All).
 * The counts follow the search, so a tab's number is what choosing it would show.
 */
export function filterCandidates(candidates: readonly Candidate[], { status, search }: Criteria) {
  const term = search.trim().toLowerCase()
  const counts = Object.fromEntries([['all', 0], ...candidateStatuses.map((s) => [s, 0])]) as CandidateCounts
  const rows: Candidate[] = []
  for (const candidate of candidates) {
    if (term && !`${candidate.fullName}\n${candidate.email}\n${candidate.positionTitle}`.toLowerCase().includes(term)) continue
    counts.all++
    if (candidate.status in counts) counts[candidate.status as keyof CandidateCounts]++
    if (!status || candidate.status === status) rows.push(candidate)
  }
  return { rows, counts }
}
