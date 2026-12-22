import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import {
  Building2,
  Layers,
  UserCog,
  FileSignature,
  FileText,
  LayoutDashboard,
  Mail,
  PanelLeft,
  ShieldCheck,
  UserCheck,
  Users,
  type LucideIcon,
} from 'lucide-react'
import { cn } from 'cn'
import { meQueryOptions } from '@/api/me-api'
import { Button } from '@/components/ui/button'
import { canOpen } from './area-access'
import { CompanySwitcher } from './company-switcher'
import { RailTip } from './rail-tip'
import { useTenants } from './tenant-context'
import { UserPanel } from './user-panel'

type NavItem = {
  label: string
  icon: LucideIcon
  to: '/' | '/sites' | '/candidates' | '/employees' | '/hs-documents' | '/contracts' | '/email-outbox' | '/email-templates' | '/members' | '/platform'
  /** Shown only to an account with the platform right (AC-34.25). */
  platformOnly?: boolean
}

const navGroups: { title: string; items: NavItem[] }[] = [
  { title: 'Overview', items: [{ label: 'Dashboard', icon: LayoutDashboard, to: '/' }] },
  {
    title: 'People',
    items: [
      { label: 'Candidates', icon: Users, to: '/candidates' },
      { label: 'Employees', icon: UserCheck, to: '/employees' },
    ],
  },
  {
    title: 'Compliance',
    items: [
      { label: 'Contracts', icon: FileSignature, to: '/contracts' },
      { label: 'H&S documents', icon: ShieldCheck, to: '/hs-documents' },
      { label: 'Email outbox', icon: Mail, to: '/email-outbox' },
      { label: 'Email templates', icon: FileText, to: '/email-templates' },
    ],
  },
  {
    title: 'Organisation',
    items: [
      { label: 'Sites', icon: Building2, to: '/sites' },
      { label: 'Members', icon: UserCog, to: '/members' },
      { label: 'Platform', icon: Layers, to: '/platform', platformOnly: true },
    ],
  },
]

/** Pending-work counts by route; a missing or zero entry shows no badge. */
export type NavCounts = Readonly<Partial<Record<NavItem['to'], number>>>

type Props = Readonly<{
  counts?: NavCounts
  /** The 64 px icon rail (desktop only). */
  collapsed?: boolean
  /** Shows the collapse button; omitted in the drawer. */
  onToggle?: () => void
  /** Called when an item is chosen (the drawer closes). */
  onNavigate?: () => void
}>

/** One navigation list for the full sidebar, the icon rail and the drawer. */
export function Sidebar({ counts, collapsed = false, onToggle, onNavigate }: Props) {
  // AC-31.15: an item follows its area's read permission, and a group left with no item loses its heading too.
  const held = useTenants()?.active.permissions
  const platformAdmin = useQuery(meQueryOptions).data?.isPlatformAdmin === true
  const groups = navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => (!item.platformOnly || platformAdmin) && canOpen(held, item.to)) }))
    .filter((group) => group.items.length > 0)
  return (
    <>
      <div className={cn('flex h-[60px] items-center gap-2.5', collapsed ? 'justify-center' : 'pr-3 pl-5')}>
        {!collapsed && (
          <>
            <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
              C
            </span>
            <span className="text-heading text-foreground">CoreSuite</span>
          </>
        )}
        {onToggle && (
          <Button
            variant="ghost"
            size="icon"
            className={cn('text-muted-foreground', !collapsed && 'ml-auto')}
            aria-label={collapsed ? 'Expand menu' : 'Collapse menu'}
            onClick={onToggle}
          >
            <PanelLeft />
          </Button>
        )}
      </div>
      <CompanySwitcher variant={collapsed ? 'rail' : 'full'} />
      <nav aria-label="Main" className={cn('flex flex-1 flex-col gap-4 py-2', collapsed ? 'px-2' : 'overflow-y-auto px-3')}>
        {groups.map((group) => (
          <div key={group.title} className="flex flex-col gap-0.5">
            {!collapsed && <p className="px-2.5 pb-1 text-xs font-semibold text-muted-foreground">{group.title}</p>}
            {group.items.map((item) => (
              <NavEntry key={item.label} item={item} count={counts?.[item.to]} collapsed={collapsed} onNavigate={onNavigate} />
            ))}
          </div>
        ))}
      </nav>
      <UserPanel collapsed={collapsed} />
    </>
  )
}

function NavEntry({ item, count = 0, collapsed, onNavigate }: Readonly<{ item: NavItem; count?: number; collapsed: boolean; onNavigate?: () => void }>) {
  const Icon = item.icon
  return (
    <Link
      to={item.to}
      activeOptions={{ exact: item.to === '/' }}
      onClick={onNavigate}
      className={cn(
        'group relative flex h-9 items-center gap-2.5 rounded-control px-2.5 text-sm font-medium text-body hover:bg-hover aria-[current=page]:bg-surface aria-[current=page]:font-semibold aria-[current=page]:text-foreground aria-[current=page]:ring-1 aria-[current=page]:ring-border',
        collapsed && 'justify-center px-0',
      )}
    >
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
