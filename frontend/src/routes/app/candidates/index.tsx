import { createFileRoute } from '@tanstack/react-router'
import { CandidatesPage } from '@/features/hr/candidates/candidates-page'
import { candidateStatuses, type CandidateStatus } from '@/features/hr/candidates/candidates-api'

// `status` is absent for the default tab (All).
type CandidatesSearch = { status?: CandidateStatus }

export const Route = createFileRoute('/app/candidates/')({
  staticData: { access: 'candidates.read' },
  // An unrecognised value falls back to All instead of an error page.
  validateSearch: (search: Record<string, unknown>): CandidatesSearch => ({
    status: candidateStatuses.find((status) => status === search.status),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const { status } = Route.useSearch()
  const navigate = Route.useNavigate()
  return <CandidatesPage status={status} onStatusChange={(next) => void navigate({ search: { status: next } })} />
}
