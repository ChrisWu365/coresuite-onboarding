import { useQuery } from '@tanstack/react-query'
import { employeeListKey, listEmployees } from '@/api/employees-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { NoSitesCard, NobodyAtSites, SiteLimitNotice } from '@/features/hr/shared/site-limit'
import { useTenants } from '@/components/layout/tenant-context'
import { Card } from '@/components/ui/card'
import { getOverview, overviewKey } from './dashboard-api'
import { RecentActivity } from './recent-activity'
import { SetupChecklist } from './setup-checklist'
import { SiteAllocation } from './site-allocation'
import { TaskList } from './task-list'
import { WorkforceRow } from './workforce-row'

/**
 * The admin home page: what needs attention today. One overview request feeds the workforce row, both task lists and the
 * site allocation; recent activity has its own query so neither failure blanks the other.
 */
export function DashboardPage() {
  // AC-55.17: a limited member gets their own shorter page, and nothing the server refuses is asked for.
  const limited = useSiteLimited()
  const noSites = Number(useTenants()?.active.siteCount) === 0
  if (!limited) return <Dashboard />
  return noSites ? (
    <div className="flex flex-col gap-5">
      <PageHeader title="Dashboard" />
      <NoSitesCard />
    </div>
  ) : (
    <SupervisorDashboard />
  )
}

/** AC-55.24: the overview counts no one who has not started, so whether anybody is there comes from the list's counts. */
function SupervisorDashboard() {
  const query = { currentOnly: true }
  // A role without `employees.read` is not asked; a failed count leaves the page as it is.
  const people = useQuery({ queryKey: employeeListKey(query), queryFn: () => listEmployees(query), enabled: useCan('employees.read') })
  if (people.isLoading) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader title="Dashboard" />
        <Loading>Loading the dashboard…</Loading>
      </div>
    )
  }
  if (people.data && Number(people.data.counts.current) === 0) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader title="Dashboard" />
        <Card>
          <NobodyAtSites />
        </Card>
      </div>
    )
  }
  return <Dashboard limited />
}

function Dashboard({ limited = false }: Readonly<{ limited?: boolean }>) {
  const overview = useQuery({ queryKey: overviewKey, queryFn: getOverview })
  // AC-31.10: the server leaves out what the member cannot read; a card for an area they cannot read would only say "nothing to do".
  const canSeeCandidates = useCan('candidates.read')
  const canSeeSites = useCan('sites.read')
  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Dashboard" />
      {limited ? <SiteLimitNotice /> : <SetupChecklist />}
      {overview.isPending && <Loading>Loading the dashboard…</Loading>}
      {overview.isError && <LoadError message="Could not load the dashboard." onRetry={() => void overview.refetch()} />}
      {overview.isSuccess && (
        <>
          <WorkforceRow workforce={overview.data.workforce} />
          <div className="grid items-start gap-5 lg:grid-cols-2">
            {canSeeCandidates && <TaskList title="Onboarding" tasks={overview.data.onboarding} />}
            <TaskList title={limited ? 'Tasks' : 'Contracts & compliance'} tasks={overview.data.compliance} />
          </div>
        </>
      )}
      <div className="grid items-start gap-5 lg:grid-cols-2">
        {overview.isSuccess && canSeeSites && <SiteAllocation title={limited ? 'Your sites' : 'Site allocation'} sites={overview.data.sites} unassigned={overview.data.unassigned} />}
        {!limited && <RecentActivity />}
      </div>
    </div>
  )
}
