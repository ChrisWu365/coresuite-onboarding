import { useQuery } from '@tanstack/react-query'
import { useEffect, useState, type ReactNode } from 'react'
import { meQueryOptions, setActiveTenant, type AccessLostReason, type MeResponse, type TenantSummary } from '@/api/me-api'
import { MeApiError } from '@/api/me-api-error'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { AccessRemovedPage, BlockedPage, NoCompanyPage } from './company-access-pages'
import { TenantContext } from './tenant-context'
import { loadHome } from './page-load'
import { chooseTenant } from './tenant-choice'
import { useAccessLost } from './use-access-lost'
import { usePermissionRefresh } from './use-permission-refresh'
import { useRememberTenant } from './use-remember-tenant'

/**
 * Holds the whole admin app until the signed-in user is known: the work company is chosen by `chooseTenant`, once per page
 * load, and no page query may run before the API client knows it. A company without access, or one that loses access
 * while a page is open, gets the blocked page instead of the app.
 */
export function TenantGate({ children }: Readonly<{ children: ReactNode }>) {
  const me = useQuery(meQueryOptions)
  if (!me.data) {
    if (me.isPending) return <Loading>Loading your company…</Loading>
    const rejected = me.error instanceof MeApiError && me.error.status === 401
    return (
      <div className="flex flex-col items-center gap-3">
        <LoadError message={me.error?.message ?? 'Could not load the current user'} onRetry={() => void me.refetch()} />
        {rejected && (
          // A plain link on purpose: a full page load re-runs the auth guard from a clean state.
          <a href="/" className="text-sm font-medium text-accent hover:underline">
            Sign in again
          </a>
        )}
      </div>
    )
  }

  return <GateForUser me={me.data}>{children}</GateForUser>
}

function GateForUser({ me, children }: Readonly<{ me: MeResponse; children: ReactNode }>) {
  const { tenants } = me
  // Chosen once per page load: a later list (after "Check again", or a refetch) never switches the company under an open page.
  const [chosenId] = useState(() => chooseTenant(tenants)?.id)
  // The companies as the page started: the name of one that later leaves the list (AC-33.23).
  const [startedWith] = useState(tenants)
  const lost = useAccessLost(chosenId)
  usePermissionRefresh() // AC-31.21
  useRememberTenant(chosenId)

  if (tenants.length === 0) {
    setActiveTenant(null)
    return <NoCompanyPage />
  }
  const tenant = tenants.find((t) => t.id === chosenId)
  if (!tenant) {
    // AC-29.31: the open company is no longer in the list (membership removed), or there was none at page load. A company is
    // never opened in place: its cache and requests could mix with another's. A page load starts clean, and `chooseTenant`
    // ignores a stale id.
    setActiveTenant(null)
    // AC-33.23: the membership itself was removed while a page was open: say so, with the other companies and sign-out.
    if (lost && lost.tenantId === chosenId && lost.reason === 'tenant_forbidden') {
      const name = startedWith.find((t) => t.id === chosenId)?.name ?? 'this company'
      return <AccessRemovedPage name={name} others={tenants} />
    }
    return <ReloadHome />
  }
  // Set while rendering, before the children's first render, so none of their requests can run without it.
  setActiveTenant(tenant.id)

  const lostHere = lost?.tenantId === tenant.id
  const context = { tenants, active: tenant }
  if (lostHere || !tenant.hasAccess) {
    return (
      <TenantContext.Provider value={context}>
        <BlockedPage tenant={tenant} expired={isExpired(tenant, lost?.reason)} lost={lostHere} />
      </TenantContext.Provider>
    )
  }
  return <TenantContext.Provider value={context}>{children}</TenantContext.Provider>
}

function ReloadHome() {
  useEffect(() => {
    loadHome()
  }, [])
  return <Loading>Loading your company…</Loading>
}

// `me` is the more recent word when it says no access; the 403's reason stands in when `me` still says access or could not be asked.
function isExpired(tenant: TenantSummary, reason: AccessLostReason | undefined): boolean {
  if (!tenant.hasAccess) return tenant.status !== 'Suspended'
  return reason === 'tenant_expired'
}
