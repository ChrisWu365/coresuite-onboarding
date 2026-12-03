import { createFileRoute } from '@tanstack/react-router'
import { SiteAssignments } from '@/features/hr/assignments/site-assignments'
import { SiteDetailPage } from '@/features/hr/sites/site-detail-page'

export const Route = createFileRoute('/sites/$siteId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { siteId } = Route.useParams()
  return <SiteDetailPage siteId={siteId} assignments={(site) => <SiteAssignments siteId={siteId} isActive={site.isActive} />} />
}
