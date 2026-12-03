import { createFileRoute } from '@tanstack/react-router'
import { PortalPage } from '@/features/hr/portal/portal-page'

export const Route = createFileRoute('/apply/$token')({
  component: RouteComponent,
})

function RouteComponent() {
  const { token } = Route.useParams()
  return <PortalPage token={token} />
}
