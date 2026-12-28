import { Outlet, createRootRoute } from '@tanstack/react-router'
import { UnsavedProvider } from '@/components/unsaved/unsaved-provider'

// No guard and no layout here: each area has its own in its layout route, and the sign-in callback needs neither.
export const Route = createRootRoute({ component: Root })

// The one "unsaved input" guard (AC-48.14 to 48.20) sits above every area, because the menus that leave the app use it too.
function Root() {
  return (
    <UnsavedProvider>
      <Outlet />
    </UnsavedProvider>
  )
}
