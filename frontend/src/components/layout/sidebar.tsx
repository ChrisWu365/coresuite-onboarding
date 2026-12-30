import { useRouter } from '@tanstack/react-router'
import {
  Building2,
  Download,
  UserCog,
  FileSignature,
  FileText,
  LayoutDashboard,
  Mail,
  ShieldCheck,
  ShieldUser,
  UserCheck,
  Users,
} from 'lucide-react'
import { canOpen } from './area-access'
import { CompanySwitcher } from './company-switcher'
import { NavEntry, type NavItem } from './nav-entry'
import type { SearchSlot } from './search-slot'
import { SidebarFrame, type SidebarView } from './sidebar-frame'
import { useTenants } from './tenant-context'

// AC-47.1: grouped by the daily work. The dashboard stands alone, without a heading.
const navGroups: { title?: string; items: NavItem[] }[] = [
  { items: [{ label: 'Dashboard', icon: LayoutDashboard, to: '/app' }] },
  {
    title: 'People',
    items: [
      { label: 'Candidates', icon: Users, to: '/app/candidates' },
      { label: 'Employees', icon: UserCheck, to: '/app/employees' },
      { label: 'Sites', icon: Building2, to: '/app/sites' },
    ],
  },
  {
    title: 'Documents & templates',
    items: [
      { label: 'Contract templates', icon: FileSignature, to: '/app/contracts' },
      { label: 'H&S documents', icon: ShieldCheck, to: '/app/hs-documents' },
      { label: 'Email templates', icon: FileText, to: '/app/email-templates' },
    ],
  },
  {
    title: 'Settings',
    items: [
      { label: 'Members', icon: UserCog, to: '/app/members' },
      { label: 'Roles', icon: ShieldUser, to: '/app/roles' },
      { label: 'Export data', icon: Download, to: '/app/export' },
      { label: 'Email log', icon: Mail, to: '/app/email-outbox' },
    ],
  },
]

/** Pending-work counts by route; a missing or zero entry shows no badge. */
export type NavCounts = Readonly<Partial<Record<NavItem['to'], number>>>

/** The company workspace's sidebar. */
export function Sidebar({ counts, search, ...view }: SidebarView & Readonly<{ counts?: NavCounts; search?: SearchSlot }>) {
  const { collapsed = false, onNavigate } = view
  // AC-31.15: an item follows the access its page declares, and a group left with no item loses its heading too.
  const held = useTenants()?.active.permissions
  const router = useRouter()
  const accessOf = (to: string) => router.matchRoutes(to, {}).at(-1)?.staticData.access
  const groups = navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => canOpen(held, accessOf(item.to))) }))
    .filter((group) => group.items.length > 0)
  return (
    <SidebarFrame
      {...view}
      label="Main"
      top={
        <>
          <CompanySwitcher variant={collapsed ? 'rail' : 'full'} />
          {search?.(collapsed ? 'rail' : 'full')}
        </>
      }
    >
      {groups.map((group) => (
        <div key={group.items[0]!.to} className="flex flex-col gap-0.5">
          {!collapsed && group.title && <p className="px-2.5 pb-1 text-xs font-semibold text-muted-foreground">{group.title}</p>}
          {group.items.map((item) => (
            <NavEntry key={item.label} item={item} count={counts?.[item.to]} collapsed={collapsed} onNavigate={onNavigate} />
          ))}
        </div>
      ))}
    </SidebarFrame>
  )
}
