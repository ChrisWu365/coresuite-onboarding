import { Link } from '@tanstack/react-router'
import { ArrowLeft, Building2 } from 'lucide-react'
import { cn } from 'cn'
import type { TenantSummary } from '@/api/me-api'
import { Badge } from '@/components/ui/badge'
import { ConsoleSwitcher } from './company-switcher'
import { NavEntry, navItemClass } from './nav-entry'
import { RailTip } from './rail-tip'
import { SidebarFrame, type SidebarView } from './sidebar-frame'
import { rememberedTenant, rememberTenant } from './tenant-choice'

/** The platform console's sidebar (AC-45.2). It needs no company: it works with none, or only suspended ones (AC-34.25). */
export function ConsoleSidebar({ tenants, ...view }: SidebarView & Readonly<{ tenants: readonly TenantSummary[] }>) {
  const { collapsed = false, onNavigate } = view
  const company = rememberedTenant(tenants)
  const label = company && `Back to ${company.name}`
  return (
    <SidebarFrame
      {...view}
      label="Platform"
      chip={<Badge tone="info">Platform</Badge>}
      top={
        <>
          <ConsoleSwitcher variant={collapsed ? 'rail' : 'full'} tenants={tenants} />
          {company && (
            <div className={collapsed ? 'px-2' : 'px-3'}>
              <Link
                to="/app"
                // AC-45.11: what the link names is what opens, also if another tab switches company in the meantime.
                onClick={() => {
                  rememberTenant(company.id)
                  onNavigate?.()
                }}
                title={collapsed ? undefined : label}
                className={cn(navItemClass, 'text-[13px]', collapsed && 'justify-center px-0')}
              >
                <ArrowLeft aria-hidden="true" className="size-4 shrink-0" />
                <span className={collapsed ? 'sr-only' : 'truncate'}>{label}</span>
                {collapsed && <RailTip label={label!} />}
              </Link>
            </div>
          )}
        </>
      }
    >
      <NavEntry item={{ label: 'Companies', icon: Building2, to: '/platform' }} collapsed={collapsed} onNavigate={onNavigate} />
    </SidebarFrame>
  )
}
