import { Outlet, createRootRoute, useLocation } from '@tanstack/react-router'
import { callbackPath, getAccessToken, signIn } from '@/auth/userManager'
import { AppShell } from '@/components/layout/app-shell'

export const Route = createRootRoute({
  // Auth guard for the whole app. The callback route is the one exception: it is where
  // the sign-in completes, so guarding it would redirect to the login page forever.
  beforeLoad: async ({ location }) => {
    if (location.pathname === callbackPath) return
    if (!(await getAccessToken())) {
      await signIn()
    }
  },
  component: RootLayout,
})

function RootLayout() {
  const pathname = useLocation({ select: (location) => location.pathname })
  if (pathname === callbackPath) {
    return <Outlet />
  }
  return (
    <AppShell>
      <Outlet />
    </AppShell>
  )
}
