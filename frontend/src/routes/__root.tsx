import { Outlet, createRootRoute, useLocation, useRouterState } from '@tanstack/react-router'
import { callbackPath, getAccessToken, signIn } from '@/auth/userManager'
import { useAttentionCounts } from '@/api/attention-counts-api'
import { canOpen } from '@/components/layout/area-access'
import { stashCompanyParam } from '@/components/layout/company-param'
import { NoAccessPage } from '@/components/layout/no-access-page'
import { TenantGate } from '@/components/layout/tenant-gate'
import { useTenants } from '@/components/layout/tenant-context'
import { AppShell } from '@/components/layout/app-shell'
import { PlatformShell } from '@/components/layout/platform-shell'
import { PortalFrame } from '@/components/layout/portal-frame'

// The public portals (candidate, H&S) live under these prefixes: anonymous, outside the admin shell.
const publicPrefixes = ['/apply/', '/hs/']

export const isPublicPath = (pathname: string) => publicPrefixes.some((prefix) => pathname.startsWith(prefix))

// The platform pages (slice 34) sit outside the tenant gate: they work with no company or a suspended one (AC-34.25).
// The router matches paths case-insensitively, so this does too.
export const isPlatformPath = (pathname: string) => /^\/platform(\/|$)/i.test(pathname)

export const Route = createRootRoute({
  // Auth guard for the whole app. Two exceptions: the callback route, where the sign-in completes
  // (guarding it would redirect to the login page forever), and the public portals (candidate, H&S), whose visitors
  // have no account and whose only credential is the link token.
  beforeLoad: async ({ location }) => {
    if (location.pathname === callbackPath || isPublicPath(location.pathname)) return
    if (!(await getAccessToken())) {
      stashCompanyParam() // AC-33.8: the sign-in round trip returns to `/` without the query
      await signIn()
    }
  },
  component: RootLayout,
})

function RootLayout() {
  const pathname = useLocation({ select: (location) => location.pathname })
  if (pathname === callbackPath) return <Outlet />
  // The portals carry their own frame: the product header and one narrow column, no shell.
  if (isPublicPath(pathname)) {
    return (
      <PortalFrame>
        <Outlet />
      </PortalFrame>
    )
  }
  if (isPlatformPath(pathname)) {
    return (
      <PlatformShell>
        <Outlet />
      </PlatformShell>
    )
  }
  return (
    <TenantGate>
      <AdminLayout pathname={pathname} />
    </TenantGate>
  )
}

/** The signed-in shell. The sidebar badges are composed here (the layout never imports a feature) and refetch on every navigation. */
function AdminLayout({ pathname }: Readonly<{ pathname: string }>) {
  const counts = useAttentionCounts(pathname)
  // AC-31.15: the one guard of every admin page. The page does not mount, so it asks for nothing it may not read.
  // The route id, not the URL: the router matches case-insensitively, so /Candidates opens the candidates route and needs its permission.
  // An unknown URL matches only the root (id `__root__`), which has no area and stays open.
  const routeId = useRouterState({ select: (state) => state.matches.at(-1)?.routeId ?? '' })
  const allowed = canOpen(useTenants()?.active.permissions, routeId)
  return (
    <AppShell
      navCounts={{
        '/candidates': Number(counts?.candidatesToReview) || 0,
        '/email-outbox': Number(counts?.failedEmails) || 0,
      }}
    >
      {allowed ? <Outlet /> : <NoAccessPage />}
    </AppShell>
  )
}
