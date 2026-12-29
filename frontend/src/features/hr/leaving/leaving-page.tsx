import { useEffect, useRef, type ReactNode } from 'react'
import type { TenantSummary } from '@/api/me-api'
import { Alert } from '@/components/ui/alert'
import { AccessHeader } from '@/components/layout/access-header'
import { CheckAgain } from '@/components/layout/check-again'
import { CompanySwitcher } from '@/components/layout/company-switcher'
import { PlatformAdminButton } from '@/components/layout/platform-admin-button'
import { usePageTitle } from '@/components/layout/use-page-title'
import { formatNzDate } from '@/features/hr/shared/format-date-time'

type Props = Readonly<{
  tenant: TenantSummary
  /** It replaced an open page: the title takes the focus and the page says that input is gone. */
  lost: boolean
  /** The export page, shown to those who may export; nothing else of the workspace is reachable. */
  exportPage: ReactNode
}>

/** AC-60.5, AC-60.6, AC-60.22: what the members of a leaving company see instead of the workspace. */
export function LeavingPage({ tenant, lost, exportPage }: Props) {
  const title = `${tenant.name} is leaving CoreSuite`
  usePageTitle(title)
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    if (lost) heading.current?.focus()
  }, [lost])
  const mayExport = tenant.permissions.includes('company_data.export')
  return (
    <div className="min-h-dvh bg-background text-body">
      <AccessHeader switcher={<CompanySwitcher variant="header" />} />
      <main className="mx-auto flex max-w-190 flex-col gap-5 px-4 pt-6 pb-10">
        <h1 ref={heading} tabIndex={-1} className="text-title tracking-[-0.01em] [overflow-wrap:anywhere] text-foreground outline-none">
          {title}
        </h1>
        {lost && <p>Anything you had not saved was lost.</p>}
        <When tenant={tenant} mayExport={mayExport} />
        {mayExport && exportPage}
        <p>Is this a mistake? Contact your CoreSuite provider: the deletion can still be cancelled.</p>
        <div className="flex flex-col gap-2">
          <CheckAgain noAccessNote="The company is still leaving. Checked just now." hasAccess={(me) => me.tenants.some((t) => t.id === tenant.id && t.hasAccess)}>
            <PlatformAdminButton />
          </CheckAgain>
        </div>
      </main>
    </div>
  )
}

/** The day of the deletion, or that it is on hold. */
function When({ tenant, mayExport }: Readonly<{ tenant: TenantSummary; mayExport: boolean }>) {
  if (tenant.deletionOnHold) {
    return (
      <>
        <Alert tone="warning" title="The deletion is on hold">
          Your CoreSuite provider decides whether the company is deleted. Nobody can change anything meanwhile.
        </Alert>
        {!mayExport && <p>An owner of your company can still export its data.</p>}
      </>
    )
  }
  const day = tenant.deletionDueAt ? formatNzDate(tenant.deletionDueAt) : undefined
  if (mayExport) {
    return (
      <Alert tone="warning" title={day ? `All data is deleted on ${day}` : 'All data is going to be deleted'}>
        Export it before then. Nobody can change anything any more. Your company must keep its employment records itself.
      </Alert>
    )
  }
  return (
    <p>
      {day ? `All its data is deleted on ${day}.` : 'All its data is going to be deleted.'} Until then an owner of your company can export it. Nobody can work in it any more.
    </p>
  )
}
