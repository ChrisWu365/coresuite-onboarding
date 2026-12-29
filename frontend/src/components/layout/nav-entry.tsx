import { Link } from '@tanstack/react-router'
import type { LucideIcon } from 'lucide-react'
import { cn } from 'cn'
import { RailTip } from './rail-tip'

export type NavItem = {
  label: string
  icon: LucideIcon
  to: '/app' | '/app/sites' | '/app/candidates' | '/app/employees' | '/app/hs-documents' | '/app/contracts' | '/app/email-outbox' | '/app/email-templates' | '/app/members' | '/app/roles' | '/app/export' | '/platform'
}

export const navItemClass =
  'group relative flex h-9 items-center gap-2.5 rounded-control px-2.5 text-sm font-medium text-body hover:bg-hover aria-[current=page]:bg-surface aria-[current=page]:font-semibold aria-[current=page]:text-foreground aria-[current=page]:ring-1 aria-[current=page]:ring-border'

/** One entry of a sidebar's navigation, in the full sidebar, the icon rail and the drawer. */
export function NavEntry({ item, count = 0, collapsed, onNavigate }: Readonly<{ item: NavItem; count?: number; collapsed: boolean; onNavigate?: () => void }>) {
  const Icon = item.icon
  return (
    <Link to={item.to} activeOptions={{ exact: item.to === '/app' }} onClick={onNavigate} className={cn(navItemClass, collapsed && 'justify-center px-0')}>
      <Icon className="size-4 shrink-0 group-aria-[current=page]:text-accent" />
      <span className={collapsed ? 'sr-only' : undefined}>{item.label}</span>
      {count > 0 && <CountBadge count={count} collapsed={collapsed} />}
      {collapsed && <RailTip label={item.label} />}
    </Link>
  )
}

/** Work waiting for the admin: a warning pill beside the label (a small pill on the corner of the icon in the rail). Screen readers also hear that it is waiting. */
function CountBadge({ count, collapsed }: Readonly<{ count: number; collapsed: boolean }>) {
  const shown = count > 99 ? '99+' : String(count)
  return (
    <span
      data-slot="nav-count"
      className={cn(
        'inline-flex h-[18px] min-w-[18px] items-center justify-center rounded-full border border-warning-border bg-warning-soft px-1 text-[11px] font-semibold text-warning tabular-nums',
        collapsed ? 'absolute top-0.5 right-1 h-4 min-w-4 text-[10px]' : 'ml-auto',
      )}
    >
      {shown}
      <span className="sr-only"> waiting</span>
    </span>
  )
}
