import { Outlet, createFileRoute } from '@tanstack/react-router'
import { requireSignIn } from '@/auth/require-sign-in'
import { PlatformShell } from '@/components/layout/platform-shell'

// Outside the tenant gate (AC-34.25). The shell mounts the pages only once the platform right is known (AC-45.3).
export const Route = createFileRoute('/platform')({
  beforeLoad: requireSignIn,
  component: () => (
    <PlatformShell>
      <Outlet />
    </PlatformShell>
  ),
})
