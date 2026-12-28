import { Building2 } from 'lucide-react'
import { lazy, Suspense } from 'react'
import type { TenantSummary } from '@/api/me-api'
import type { WorkspaceMenuProps } from './company-menu'
import { CompanyTrigger, type SwitcherVariant } from './company-trigger'
import { RailTip } from './rail-tip'
import { useTenants } from './tenant-context'
import { usePlatformAdmin } from './use-platform-admin'
import { consoleValue } from './workspace-value'

// The dropdown (Radix) is a chunk of its own, loaded only where there is something to choose.
const CompanyMenu = lazy(() => import('./company-menu'))

/** The menu, with the sidebar's spacing around it. */
function WorkspaceMenu(props: WorkspaceMenuProps) {
  return (
    <Spaced variant={props.variant}>
      <Suspense fallback={<CompanyTrigger name={props.name} variant={props.variant} inConsole={props.current === consoleValue} disabled />}>
        <CompanyMenu {...props} />
      </Suspense>
    </Spaced>
  )
}

// The sidebar's spacing lives here, so a place with nothing to show gets no empty gap.
function Spaced({ variant, children }: Readonly<{ variant: SwitcherVariant; children: React.ReactNode }>) {
  if (variant === 'header') return children
  return <div className={variant === 'rail' ? 'flex justify-center px-2 pb-1' : 'px-3 pb-2'}>{children}</div>
}

/**
 * The top left of the company workspace and the header of the blocked page. With several companies, or the platform right, a
 * menu (AC-45.8, AC-45.9); otherwise the company's name as plain text (AC-45.7), which the blocked page's title already says.
 */
export function CompanySwitcher({ variant }: Readonly<{ variant: SwitcherVariant }>) {
  const context = useTenants()
  const platform = usePlatformAdmin()
  if (!context) return null
  const { tenants, active } = context
  if (tenants.length > 1 || platform) {
    return <WorkspaceMenu tenants={tenants} current={active.id} name={active.name} variant={variant} platform={platform} />
  }
  if (variant === 'header') return null
  return (
    <Spaced variant={variant}>
      <PlainName name={active.name} rail={variant === 'rail'} />
    </Spaced>
  )
}

function PlainName({ name, rail }: Readonly<{ name: string; rail: boolean }>) {
  if (rail) {
    return (
      <span role="img" tabIndex={0} aria-label={name} className="group relative flex size-9 items-center justify-center rounded-control text-muted-foreground">
        <Building2 aria-hidden="true" className="size-4" />
        <RailTip label={name} />
      </span>
    )
  }
  return (
    <p title={name} className="flex h-9 items-center gap-2 px-2.5 text-[13px] font-semibold text-foreground">
      <Building2 aria-hidden="true" className="size-4 shrink-0 text-muted-foreground" />
      <span className="truncate">{name}</span>
    </p>
  )
}

/** AC-45.10: the console's switcher: only the companies the user belongs to, none of them ticked. */
export function ConsoleSwitcher({ variant, tenants }: Readonly<{ variant: SwitcherVariant; tenants: readonly TenantSummary[] }>) {
  return <WorkspaceMenu tenants={tenants} current={consoleValue} name="Platform Admin" variant={variant} platform />
}

/** AC-33.23: the switcher of the page that replaces one whose company the user lost: every company they still have, none ticked. */
export function SwitchFromLost({ tenants }: Readonly<{ tenants: readonly TenantSummary[] }>) {
  const platform = usePlatformAdmin()
  return <WorkspaceMenu tenants={tenants} current={undefined} name={undefined} variant="header" platform={platform} />
}
