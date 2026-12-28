import { Outlet, createFileRoute, useLocation, useRouterState } from '@tanstack/react-router'
import { useAttentionCounts } from '@/api/attention-counts-api'
import { requireSignIn } from '@/auth/require-sign-in'
import { AppShell } from '@/components/layout/app-shell'
import { canOpen } from '@/components/layout/area-access'
import { NoAccessPage } from '@/components/layout/no-access-page'
import { useTenants } from '@/components/layout/tenant-context'
import { TenantGate } from '@/components/layout/tenant-gate'

/** The company workspace: sign-in, then the company, then the page's permission, inside the company shell. */
export const Route = createFileRoute('/app')({
  beforeLoad: requireSignIn,
  component: () => (
    <TenantGate>
      <Workspace />
    </TenantGate>
  ),
})

/** The sidebar badges are composed here (the layout never imports a feature) and refetch on every navigation. */
function Workspace() {
  const pathname = useLocation({ select: (location) => location.pathname })
  const counts = useAttentionCounts(pathname)
  // AC-31.15: the one guard of every company page. The page does not mount, so it asks for nothing it may not read.
  // The declaration of the matched route, not the URL text: the router matches case-insensitively.
  const access = useRouterState({ select: (state) => state.matches.at(-1)?.staticData.access })
  const allowed = canOpen(useTenants()?.active.permissions, access)
  return (
    <AppShell
      navCounts={{
        '/app/candidates': Number(counts?.candidatesNeedingYou) || 0,
        '/app/email-outbox': Number(counts?.failedEmails) || 0,
      }}
    >
      {allowed ? <Outlet /> : <NoAccessPage />}
    </AppShell>
  )
}
