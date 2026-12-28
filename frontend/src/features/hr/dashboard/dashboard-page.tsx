import { useQuery } from '@tanstack/react-query'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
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
  const overview = useQuery({ queryKey: overviewKey, queryFn: getOverview })
  // AC-31.10: the server leaves out what the member cannot read; a card for an area they cannot read would only say "nothing to do".
  const canSeeCandidates = useCan('candidates.read')
  const canSeeSites = useCan('sites.read')
  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Dashboard" />
      <SetupChecklist />
      {overview.isPending && <Loading>Loading the dashboard…</Loading>}
      {overview.isError && <LoadError message="Could not load the dashboard." onRetry={() => void overview.refetch()} />}
      {overview.isSuccess && (
        <>
          <WorkforceRow workforce={overview.data.workforce} />
          <div className="grid items-start gap-5 lg:grid-cols-2">
            {canSeeCandidates && <TaskList title="Onboarding" tasks={overview.data.onboarding} />}
            <TaskList title="Contracts & compliance" tasks={overview.data.compliance} />
          </div>
        </>
      )}
      <div className="grid items-start gap-5 lg:grid-cols-2">
        {overview.isSuccess && canSeeSites && <SiteAllocation sites={overview.data.sites} unassigned={overview.data.unassigned} />}
        <RecentActivity />
      </div>
    </div>
  )
}
