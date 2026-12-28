import { useRouter } from '@tanstack/react-router'
import {
  Building2,
  UserCog,
  FileSignature,
  FileText,
  LayoutDashboard,
  Mail,
  ShieldCheck,
  UserCheck,
  Users,
} from 'lucide-react'
import { canOpen } from './area-access'
import { CompanySwitcher } from './company-switcher'
import { NavEntry, type NavItem } from './nav-entry'
import { SidebarFrame, type SidebarView } from './sidebar-frame'
import { useTenants } from './tenant-context'

const navGroups: { title: string; items: NavItem[] }[] = [
  { title: 'Overview', items: [{ label: 'Dashboard', icon: LayoutDashboard, to: '/app' }] },
  {
    title: 'People',
    items: [
      { label: 'Candidates', icon: Users, to: '/app/candidates' },
      { label: 'Employees', icon: UserCheck, to: '/app/employees' },
    ],
  },
  {
    title: 'Compliance',
    items: [
      { label: 'Contracts', icon: FileSignature, to: '/app/contracts' },
      { label: 'H&S documents', icon: ShieldCheck, to: '/app/hs-documents' },
      { label: 'Email outbox', icon: Mail, to: '/app/email-outbox' },
      { label: 'Email templates', icon: FileText, to: '/app/email-templates' },
    ],
  },
  {
    title: 'Organisation',
    items: [
      { label: 'Sites', icon: Building2, to: '/app/sites' },
      { label: 'Members', icon: UserCog, to: '/app/members' },
    ],
  },
]

/** Pending-work counts by route; a missing or zero entry shows no badge. */
export type NavCounts = Readonly<Partial<Record<NavItem['to'], number>>>

/** The company workspace's sidebar. */
export function Sidebar({ counts, ...view }: SidebarView & Readonly<{ counts?: NavCounts }>) {
  const { collapsed = false, onNavigate } = view
  // AC-31.15: an item follows the access its page declares, and a group left with no item loses its heading too.
  const held = useTenants()?.active.permissions
  const router = useRouter()
  const accessOf = (to: string) => router.matchRoutes(to, {}).at(-1)?.staticData.access
  const groups = navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => canOpen(held, accessOf(item.to))) }))
    .filter((group) => group.items.length > 0)
  return (
    <SidebarFrame {...view} label="Main" top={<CompanySwitcher variant={collapsed ? 'rail' : 'full'} />}>
      {groups.map((group) => (
        <div key={group.title} className="flex flex-col gap-0.5">
          {!collapsed && <p className="px-2.5 pb-1 text-xs font-semibold text-muted-foreground">{group.title}</p>}
          {group.items.map((item) => (
            <NavEntry key={item.label} item={item} count={counts?.[item.to]} collapsed={collapsed} onNavigate={onNavigate} />
          ))}
        </div>
      ))}
    </SidebarFrame>
  )
}
