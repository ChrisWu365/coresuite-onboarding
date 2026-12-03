import { createFileRoute } from '@tanstack/react-router'
import { SiteDetailPage } from '@/features/hr/sites/site-detail-page'

export const Route = createFileRoute('/sites/$siteId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { siteId } = Route.useParams()
  return <SiteDetailPage siteId={siteId} />
}
