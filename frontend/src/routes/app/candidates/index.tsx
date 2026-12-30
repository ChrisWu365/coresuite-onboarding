import { createFileRoute } from '@tanstack/react-router'
import { CandidateBar } from '@/features/hr/bulk-actions/candidate-bar'
import { candidateTabs, type CandidateView } from '@/features/hr/candidates/candidate-filter'
import { CandidatesPage } from '@/features/hr/candidates/candidates-page'
import { candidateStatuses } from '@/features/hr/candidates/candidates-api'
import { pageParam } from '@/lib/page-param'

// `sort` is absent for the default order (newest first), `page` for page 1.
const sorts = ['Oldest', 'Name'] as const
type CandidatesSearch = CandidateView & { sort?: (typeof sorts)[number]; page?: number }

export const Route = createFileRoute('/app/candidates/')({
  staticData: { access: 'candidates.read' },
  // An unrecognised value is dropped, so it falls back to the default list instead of an error page.
  validateSearch: (search: Record<string, unknown>): CandidatesSearch => ({
    tab: candidateTabs.filter((tab) => tab !== 'in-progress').find((tab) => tab === search.tab),
    task: search.task === 'link-expired' ? 'link-expired' : undefined,
    status: candidateStatuses.find((status) => status === search.status),
    sort: sorts.find((sort) => sort === search.sort),
    page: pageParam(search.page),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const { sort, page = 1, ...view } = Route.useSearch()
  const navigate = Route.useNavigate()
  // `state: true` keeps the search text, which lives in the history entry. Only paging keeps `page`.
  const change = (search: CandidatesSearch) => void navigate({ search, state: true })
  return (
    <CandidatesPage
      bulkBar={(list) => <CandidateBar {...list} />}
      view={view}
      onViewChange={(next) => change({ ...next, sort })}
      sort={sort}
      onSortChange={(next) => change({ ...view, sort: next })}
      page={page}
      onPageChange={(next) => change({ ...view, sort, page: next > 1 ? next : undefined })}
    />
  )
}
