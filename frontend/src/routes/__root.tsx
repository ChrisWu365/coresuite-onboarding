import { Outlet, createRootRoute, useLocation } from '@tanstack/react-router'
import { callbackPath, getAccessToken, signIn } from '@/auth/userManager'
import { AppShell } from '@/components/layout/app-shell'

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
  if (pathname === callbackPath || isPublicPath(pathname)) {
    return <Outlet />
  }
  return (
    <AppShell>
      <Outlet />
    </AppShell>
  )
}
