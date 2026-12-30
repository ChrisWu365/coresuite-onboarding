import { useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query'
import { useEffect, useState, type ReactNode } from 'react'
import { meQueryOptions, setActiveTenant, type AccessLostReason, type MeResponse, type TenantSummary } from '@/api/me-api'
import { MeApiError } from '@/api/me-api-error'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { AccessRemovedPage, BlockedPage, NoCompanyPage } from './company-access-pages'
import { SignInAgain } from './sign-in-again'
import { TenantContext } from './tenant-context'
import { loadHome } from './page-load'
import { chooseTenant } from './tenant-choice'
import { useAccessLost } from './use-access-lost'
import { usePermissionRefresh } from './use-permission-refresh'
import { useRememberTenant } from './use-remember-tenant'

type GateProps = Readonly<{
  children: ReactNode
  /** The page of a leaving company (AC-60.5). The route passes it in: this layer never imports a feature. */
  leavingPage: (tenant: TenantSummary, lost: boolean) => ReactNode
}>

/**
 * Holds the whole admin app until the signed-in user is known: the work company is chosen by `chooseTenant`, once per mount
 * of the gate (the console in between unmounts it), and no page query may run before the API client knows it. Opening another
 * company over a used query cache forces a page load (`heldCompany`). A company without access, or one that loses access
 * while a page is open, gets the blocked page instead of the app; one that is leaving gets `leavingPage`.
 */
export function TenantGate({ children, leavingPage }: GateProps) {
  const me = useQuery(meQueryOptions)
  const queryClient = useQueryClient()
  // AC-45.11: after a change in the console the cached `me` is out of date until it is read again, and no page may open on
  // it. Judged at mount only: a later refetch (permissions) must not unmount an open page. A failed read keeps the old answer.
  const [outdated] = useState(() => queryClient.getQueryState(meQueryOptions.queryKey)?.isInvalidated === true)
  if (me.data && outdated && !me.isFetchedAfterMount) return <Loading>Loading your company…</Loading>
  if (!me.data) {
    if (me.isPending) return <Loading>Loading your company…</Loading>
    const rejected = me.error instanceof MeApiError && me.error.status === 401
    return (
      <div className="flex flex-col items-center gap-3">
        <LoadError message={me.error?.message ?? 'Could not load the current user'} onRetry={() => void me.refetch()} />
        {rejected && <SignInAgain className="text-sm font-medium text-accent hover:underline">Sign in again</SignInAgain>}
      </div>
    )
  }

  return (
    <GateForUser me={me.data} leavingPage={leavingPage}>
      {children}
    </GateForUser>
  )
}

// The company whose data each query cache holds. Query keys carry no tenant, and the gate can mount again over the same
// cache (workspace, console, workspace: AC-45.11).
const heldCompany = new WeakMap<QueryClient, string>()

function GateForUser({ me, children, leavingPage }: GateProps & Readonly<{ me: MeResponse }>) {
  const { tenants } = me
  // Chosen once per mount: a later list (after "Check again", or a refetch) never switches the company under an open page.
  const [chosenId] = useState(() => chooseTenant(tenants)?.id)
  // The companies as the page started: the name of one that later leaves the list (AC-33.23).
  const [startedWith] = useState(tenants)
  const queryClient = useQueryClient()
  // Judged once per mount: another company than the cache holds is only ever opened by a page load.
  const [foreignCache] = useState(() => chosenId !== undefined && (heldCompany.get(queryClient) ?? chosenId) !== chosenId)
  const lost = useAccessLost(chosenId)
  usePermissionRefresh(chosenId) // AC-31.21, AC-55.25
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
  if (foreignCache) {
    setActiveTenant(null)
    return <ReloadHome />
  }
  heldCompany.set(queryClient, tenant.id)
  // Set while rendering, before the children's first render, so none of their requests can run without it.
  setActiveTenant(tenant.id)

  const lostHere = lost?.tenantId === tenant.id
  const context = { tenants, active: tenant }
  // Leaving before everything else: such a company has no access either, and that is not the reason to name.
  if (tenant.status === 'Leaving' || (lostHere && lost?.reason === 'tenant_leaving')) {
    return (
      <TenantContext.Provider value={context}>
        {leavingPage(tenant, lostHere)}
      </TenantContext.Provider>
    )
  }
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
