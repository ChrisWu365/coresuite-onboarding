import { createFileRoute } from '@tanstack/react-router'
import { HsPortalPage } from '@/features/hr/hs-portal/hs-portal-page'

export const Route = createFileRoute('/_portal/hs/$token')({
  component: RouteComponent,
})

function RouteComponent() {
  const { token } = Route.useParams()
  return <HsPortalPage token={token} />
}
