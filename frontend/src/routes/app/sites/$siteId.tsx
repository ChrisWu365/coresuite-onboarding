import { createFileRoute } from '@tanstack/react-router'
import { useCan } from '@/components/layout/use-can'
import { ActiveAssignmentCount } from '@/features/hr/assignments/active-assignment-count'
import { SiteAssignments } from '@/features/hr/assignments/site-assignments'
import { useSiteAssignments } from '@/features/hr/assignments/use-site-assignments'
import { SiteDetailPage } from '@/features/hr/sites/site-detail-page'

export const Route = createFileRoute('/app/sites/$siteId')({
  staticData: { access: 'sites.read' },
  component: RouteComponent,
})

// The assignments belong to another feature: the route composes them into the site page, which never imports it.
// They are the people of another area: not shown, and not requested, without `employees.read` (AC-31.15).
function RouteComponent() {
  const { siteId } = Route.useParams()
  const canSeePeople = useCan('employees.read')
  // Reads the cache entry the summary and the card fill once the site has loaded (it asks for nothing itself).
  const current = useSiteAssignments(siteId, false)
  return (
    <SiteDetailPage
      siteId={siteId}
      peopleAssigned={canSeePeople ? <ActiveAssignmentCount siteId={siteId} /> : undefined}
      currentAssignments={canSeePeople ? { count: current.data?.filter((a) => a.isActive).length, failed: current.isError && !current.data } : undefined}
      assignments={(site) => (canSeePeople ? <SiteAssignments siteId={siteId} isActive={site.isActive} /> : null)}
    />
  )
}
