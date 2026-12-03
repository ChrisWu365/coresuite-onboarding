import { Outlet, createRootRoute, useLocation } from '@tanstack/react-router'
import { callbackPath, getAccessToken, signIn } from '@/auth/userManager'
import { AppShell } from '@/components/layout/app-shell'

// The public candidate portal lives under this prefix: anonymous, outside the admin shell.
const publicPrefix = '/apply/'

export const isPublicPath = (pathname: string) => pathname.startsWith(publicPrefix)

export const Route = createRootRoute({
  // Auth guard for the whole app. Two exceptions: the callback route, where the sign-in completes
  // (guarding it would redirect to the login page forever), and the candidate portal, whose visitors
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
