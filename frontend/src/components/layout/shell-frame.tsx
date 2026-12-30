import { Menu } from 'lucide-react'
import { lazy, Suspense, useState, type ReactNode } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import type { SearchSlot } from './search-slot'
import type { SidebarView } from './sidebar-frame'
import { useSidebarCollapsed } from './use-sidebar-collapsed'

const MobileDrawer = lazy(() => import('./mobile-drawer'))

/**
 * The signed-in layout of both areas: a sidebar (240 px, or a 64 px icon rail the user can choose) from 1024 px up, and below
 * that a slim bar whose menu button opens the same sidebar in a drawer. There is no top bar: pages render their own `PageHeader`.
 */
export function ShellFrame({
  sidebar,
  search,
  children,
}: Readonly<{ sidebar: (view: SidebarView) => ReactNode; search?: SearchSlot; children: ReactNode }>) {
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
        {sidebar({ collapsed, onToggle: toggle })}
      </aside>

      <div className="flex h-14 items-center gap-2 border-b border-border bg-background px-3 lg:hidden">
        <Button variant="ghost" size="icon" aria-label="Open menu" onClick={() => {
            setDrawerRequested(true)
            setDrawerOpen(true)
          }}>
          <Menu />
        </Button>
        <span className="text-heading text-foreground">CoreSuite</span>
        {search && <div className="ml-auto">{search('bar')}</div>}
      </div>
      {/* Mounted on the first open only: the drawer's dialog code is a separate chunk. It stays mounted afterwards so it can close with its animation. */}
      {drawerRequested && (
        <Suspense fallback={null}>
          <MobileDrawer open={drawerOpen} onOpenChange={setDrawerOpen}>
            {sidebar({ onNavigate: () => setDrawerOpen(false) })}
          </MobileDrawer>
        </Suspense>
      )}

      <div className={collapsed ? 'lg:pl-16' : 'lg:pl-60'}>
        {/* Focusable from code only: the search returns the focus here when nothing had it. */}
        <main tabIndex={-1} className="mx-auto max-w-[1240px] px-4 pt-6 pb-10 outline-none sm:px-8">
          {children}
        </main>
      </div>
    </div>
  )
}
