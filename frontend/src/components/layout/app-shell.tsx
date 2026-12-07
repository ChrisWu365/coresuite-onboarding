import { Link, useLocation } from '@tanstack/react-router'
import {
  Building2,
  FileSignature,
  FileText,
  LayoutDashboard,
  Mail,
  ShieldCheck,
  UserCheck,
  Users,
  type LucideIcon,
} from 'lucide-react'
import { createContext, use, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { UserPanel } from './user-panel'

// `to` is set only for pages that exist; the other items are shown disabled until their slice ships.
type NavItem = { label: string; icon: LucideIcon; to?: '/' | '/sites' | '/candidates' | '/employees' | '/hs-documents' | '/contracts' | '/email-outbox' | '/email-templates' }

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
  { title: 'Organisation', items: [{ label: 'Sites', icon: Building2, to: '/sites' }] },
]

// The header's right-hand slot. Pages render below the header, so they reach it through a portal.
const HeaderActionSlot = createContext<HTMLElement | null>(null)

/** Renders its children (the page's primary action button) on the right of the sticky header. */
export function HeaderAction({ children }: Readonly<{ children: ReactNode }>) {
  const slot = use(HeaderActionSlot)
  return slot && createPortal(children, slot)
}

const navItemClass = 'flex items-center gap-2 rounded-md px-2 py-1.5 text-sm font-medium'

export function AppShell({ children }: Readonly<{ children: ReactNode }>) {
  const pathname = useLocation({ select: (location) => location.pathname })
  const current = navGroups.flatMap((group) => group.items).find((item) => item.to === pathname)
  const [actionSlot, setActionSlot] = useState<HTMLElement | null>(null)

  return (
    <div className="min-h-screen bg-slate-50/50 text-slate-900">
      <aside className="fixed inset-y-0 left-0 flex w-64 flex-col border-r border-slate-200/80 bg-white">
        <div className="flex h-14 items-center px-4 text-sm font-semibold">CoreSuite HRMS</div>
        <nav className="flex flex-1 flex-col gap-4 overflow-y-auto px-2 py-2">
          {navGroups.map((group) => (
            <div key={group.title} className="flex flex-col gap-0.5">
              <p className="px-2 pb-1 text-xs font-medium text-slate-500">{group.title}</p>
              {group.items.map((item) => (
                <NavEntry key={item.label} item={item} />
              ))}
            </div>
          ))}
        </nav>
        <UserPanel />
      </aside>

      <div className="pl-64">
        <header className="sticky top-0 z-10 flex h-14 items-center border-b border-slate-200/80 bg-white px-6">
          <nav aria-label="Breadcrumb" className="flex items-center gap-2 text-sm">
            <span className="text-slate-500">CoreSuite</span>
            {current && (
              <>
                <span className="text-slate-300">/</span>
                <span className="font-medium">{current.label}</span>
              </>
            )}
          </nav>
          <div ref={setActionSlot} className="ml-auto flex items-center gap-2" />
        </header>
        <main className="mx-auto flex max-w-7xl flex-col gap-6 p-6">
          <HeaderActionSlot value={actionSlot}>{children}</HeaderActionSlot>
        </main>
      </div>
    </div>
  )
}

function NavEntry({ item }: Readonly<{ item: NavItem }>) {
  const Icon = item.icon
  if (!item.to) {
    return (
      <span aria-disabled="true" className={`${navItemClass} cursor-not-allowed text-slate-400`}>
        <Icon className="size-4" />
        {item.label}
      </span>
    )
  }
  return (
    <Link
      to={item.to}
      activeOptions={{ exact: item.to === '/' }}
      className={`${navItemClass} text-slate-700 hover:bg-slate-100`}
      activeProps={{ className: 'bg-indigo-50 text-indigo-600 hover:bg-indigo-50' }}
    >
      <Icon className="size-4" />
      {item.label}
    </Link>
  )
}
