import { Outlet, createFileRoute } from '@tanstack/react-router'
import { PortalFrame } from '@/components/layout/portal-frame'

// The public portals: no sign-in, because their visitors have no account and their only credential is the link token.
export const Route = createFileRoute('/_portal')({
  component: () => (
    <PortalFrame>
      <Outlet />
    </PortalFrame>
  ),
})
