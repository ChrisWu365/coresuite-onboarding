import { Outlet, createFileRoute, useLocation, useRouterState } from '@tanstack/react-router'
import { lazy, Suspense } from 'react'
import { useAttentionCounts } from '@/api/attention-counts-api'
import { requireSignIn } from '@/auth/require-sign-in'
import { AppShell } from '@/components/layout/app-shell'
import { canOpen } from '@/components/layout/area-access'
import { NoAccessPage } from '@/components/layout/no-access-page'
import { useTenants } from '@/components/layout/tenant-context'
import { TenantGate } from '@/components/layout/tenant-gate'
import type { TenantSummary } from '@/api/me-api'
import { Loading } from '@/components/ui/loading'
import { useSearchBox } from '@/features/hr/search/use-search-box'

// The page of a leaving company with the export page inside it (AC-60.6), composed here; both are loaded only there.
const LeavingPage = lazy(async () => ({ default: (await import('@/features/hr/leaving/leaving-page')).LeavingPage }))
const LeavingExport = lazy(async () => ({ default: (await import('@/features/hr/data-export/data-export-page')).DataExportPage }))
const leavingPage = (tenant: TenantSummary, lost: boolean) => (
  <Suspense fallback={<Loading>Loading your company…</Loading>}>
    <LeavingPage tenant={tenant} lost={lost} exportPage={<LeavingExport embedded />} />
  </Suspense>
)

/** The company workspace: sign-in, then the company, then the page's permission, inside the company shell. */
export const Route = createFileRoute('/app')({
  beforeLoad: requireSignIn,
  component: () => (
    <TenantGate leavingPage={leavingPage}>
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
  const search = useSearchBox()
  return (
    <AppShell
      search={search.slot}
      navCounts={{
        '/app/candidates': Number(counts?.candidatesNeedingYou) || 0,
        '/app/email-outbox': Number(counts?.failedEmails) || 0,
      }}
    >
      {allowed ? <Outlet /> : <NoAccessPage />}
      {search.element}
    </AppShell>
  )
}
