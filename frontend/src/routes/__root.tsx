import { Outlet, createRootRoute, useLocation } from '@tanstack/react-router'
import { callbackPath, getAccessToken, signIn } from '@/auth/userManager'
import { useAttentionCounts } from '@/api/attention-counts-api'
import { TenantGate } from '@/components/layout/tenant-gate'
import { AppShell } from '@/components/layout/app-shell'
import { PortalFrame } from '@/components/layout/portal-frame'

// The public portals (candidate, H&S) live under these prefixes: anonymous, outside the admin shell.
const publicPrefixes = ['/apply/', '/hs/']

export const isPublicPath = (pathname: string) => publicPrefixes.some((prefix) => pathname.startsWith(prefix))

export const Route = createRootRoute({
  // Auth guard for the whole app. Two exceptions: the callback route, where the sign-in completes
  // (guarding it would redirect to the login page forever), and the public portals (candidate, H&S), whose visitors
  // have no account and whose only credential is the link token.
  beforeLoad: async ({ location }) => {
    if (location.pathname === callbackPath || isPublicPath(location.pathname)) return
    if (!(await getAccessToken())) {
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
  return (
    <TenantGate>
      <AdminLayout pathname={pathname} />
    </TenantGate>
  )
}

/** The signed-in shell. The sidebar badges are composed here (the layout never imports a feature) and refetch on every navigation. */
function AdminLayout({ pathname }: Readonly<{ pathname: string }>) {
  const counts = useAttentionCounts(pathname)
  return (
    <AppShell
      navCounts={{
        '/candidates': Number(counts?.candidatesToReview) || 0,
        '/email-outbox': Number(counts?.failedEmails) || 0,
      }}
    >
      <Outlet />
    </AppShell>
  )
}
