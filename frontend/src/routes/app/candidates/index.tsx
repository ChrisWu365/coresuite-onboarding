import { createFileRoute } from '@tanstack/react-router'
import { candidateTabs, type CandidateView } from '@/features/hr/candidates/candidate-filter'
import { CandidatesPage } from '@/features/hr/candidates/candidates-page'
import { candidateStatuses } from '@/features/hr/candidates/candidates-api'

export const Route = createFileRoute('/app/candidates/')({
  staticData: { access: 'candidates.read' },
  // An unrecognised value is dropped, so it falls back to the default list instead of an error page.
  validateSearch: (search: Record<string, unknown>): CandidateView => ({
    tab: candidateTabs.filter((tab) => tab !== 'in-progress').find((tab) => tab === search.tab),
    task: search.task === 'link-expired' ? 'link-expired' : undefined,
    status: candidateStatuses.find((status) => status === search.status),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const view = Route.useSearch()
  const navigate = Route.useNavigate()
  // `state: true` keeps the search text, which lives in the history entry.
  return <CandidatesPage view={view} onViewChange={(next) => void navigate({ search: next, state: true })} />
}
