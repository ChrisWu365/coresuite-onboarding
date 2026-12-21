import { lazy, Suspense } from 'react'
import type { TenantSummary } from '@/api/me-api'
import { CompanyTrigger, type SwitcherVariant } from './company-trigger'
import { useTenants } from './tenant-context'

// The dropdown (Radix) is a chunk of its own, loaded only for a user with several companies.
const CompanyMenu = lazy(() => import('./company-menu'))

/** AC-33.23: the switcher of the page that replaces one whose company the user lost: every company they still have, none ticked. */
export function SwitchFromLost({ tenants }: Readonly<{ tenants: readonly TenantSummary[] }>) {
  return (
    <Suspense fallback={<CompanyTrigger name={undefined} variant="header" disabled />}>
      <CompanyMenu tenants={tenants} active={undefined} variant="header" />
    </Suspense>
  )
}

/** AC-29.31 / AC-37.4: lets a user with several companies choose; renders nothing for one company (and loads no menu code). */
export function CompanySwitcher({ variant }: Readonly<{ variant: SwitcherVariant }>) {
  const tenants = useTenants()
  if (!tenants || tenants.tenants.length < 2) return null
  const { active } = tenants
  const switcher = (
    <Suspense fallback={<CompanyTrigger name={active.name} variant={variant} disabled />}>
      <CompanyMenu tenants={tenants.tenants} active={active} variant={variant} />
    </Suspense>
  )
  // The sidebar's spacing lives here, so a user with one company gets no empty gap under the brand row.
  if (variant === 'header') return switcher
  return <div className={variant === 'rail' ? 'flex justify-center px-2 pb-1' : 'px-3 pb-2'}>{switcher}</div>
}
