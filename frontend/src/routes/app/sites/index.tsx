import { createFileRoute } from '@tanstack/react-router'
import { SitesPage } from '@/features/hr/sites/sites-page'

// `inactive` is absent for the default list (active sites only).
type SitesSearch = { inactive?: true }

export const Route = createFileRoute('/app/sites/')({
  staticData: { access: 'sites.read' },
  validateSearch: (search: Record<string, unknown>): SitesSearch => ({ inactive: search.inactive === true || search.inactive === 'true' ? true : undefined }),
  component: RouteComponent,
})

function RouteComponent() {
  const { inactive } = Route.useSearch()
  const navigate = Route.useNavigate()
  // `state: true` keeps the search text, which lives in the history entry.
  return <SitesPage showInactive={inactive === true} onShowInactiveChange={(next) => void navigate({ search: { inactive: next || undefined }, state: true })} />
}
