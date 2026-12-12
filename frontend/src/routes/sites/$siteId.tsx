import { createFileRoute } from '@tanstack/react-router'
import { ActiveAssignmentCount } from '@/features/hr/assignments/active-assignment-count'
import { SiteAssignments } from '@/features/hr/assignments/site-assignments'
import { SiteDetailPage } from '@/features/hr/sites/site-detail-page'

export const Route = createFileRoute('/sites/$siteId')({
  component: RouteComponent,
})

// The assignments belong to another feature: the route composes them into the site page, which never imports it.
function RouteComponent() {
  const { siteId } = Route.useParams()
  return (
    <SiteDetailPage
      siteId={siteId}
      peopleAssigned={<ActiveAssignmentCount siteId={siteId} />}
      assignments={(site) => <SiteAssignments siteId={siteId} isActive={site.isActive} />}
    />
  )
}
