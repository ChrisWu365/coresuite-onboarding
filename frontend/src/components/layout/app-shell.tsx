import { Menu } from 'lucide-react'
import { lazy, Suspense, useState, type ReactNode } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { PastDueBanner } from './past-due-banner'
import { Sidebar, type NavCounts } from './sidebar'
import { useSidebarCollapsed } from './use-sidebar-collapsed'

const MobileDrawer = lazy(() => import('./mobile-drawer'))

/**
 * The signed-in layout: a sidebar (240 px, or a 64 px icon rail the admin can choose) from 1024 px up, and below that a
 * slim bar whose menu button opens the same navigation in a drawer. There is no top bar: pages render their own `PageHeader`.
 */
export function AppShell({ children, navCounts }: Readonly<{ children: ReactNode; navCounts?: NavCounts }>) {
  const [collapsed, toggle] = useSidebarCollapsed()
  const [drawerOpen, setDrawerOpen] = useState(false)
  const [drawerRequested, setDrawerRequested] = useState(false)

  return (
    <div className="min-h-screen bg-background text-body">
      <aside
        className={cn(
          'fixed inset-y-0 left-0 z-30 hidden flex-col border-r border-border bg-background lg:flex',
          collapsed ? 'w-16' : 'w-60',
        )}
      >
        <Sidebar collapsed={collapsed} onToggle={toggle} counts={navCounts} />
      </aside>

      <div className="flex h-14 items-center gap-2 border-b border-border bg-background px-3 lg:hidden">
        <Button variant="ghost" size="icon" aria-label="Open menu" onClick={() => {
            setDrawerRequested(true)
            setDrawerOpen(true)
          }}>
          <Menu />
        </Button>
        <span className="text-heading text-foreground">CoreSuite</span>
      </div>
      {/* Mounted on the first open only: the drawer's dialog code is a separate chunk. It stays mounted afterwards so it can close with its animation. */}
      {drawerRequested && (
        <Suspense fallback={null}>
          <MobileDrawer open={drawerOpen} onOpenChange={setDrawerOpen} counts={navCounts} />
        </Suspense>
      )}

      <div className={collapsed ? 'lg:pl-16' : 'lg:pl-60'}>
        <main className="mx-auto max-w-[1240px] px-4 pt-6 pb-10 sm:px-8">
          <PastDueBanner />
          {children}
        </main>
      </div>
    </div>
  )
}
