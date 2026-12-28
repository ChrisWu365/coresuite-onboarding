import { useQuery } from '@tanstack/react-query'
import { UserCheck } from 'lucide-react'
import { useMemo } from 'react'
import { employeeListKey, employeeTaskKey, listEmployees, type Employee, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useTenants } from '@/components/layout/tenant-context'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { FocusBar } from '@/components/ui/focus-bar'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { useSearchText } from '@/features/hr/shared/use-search-text'
import { filterEmployees, type EmployeeTab } from './employee-filter'
import { EmployeeSiteFilter } from './employee-site-filter'
import { employeeTasks, type EmployeeTaskSlug } from './employee-tasks'
import { EmployeesTable } from './employees-table'
import { lifecycleStatuses } from './employees-api'

const noEmployees: Employee[] = []
const messageClass = 'p-12 text-center text-sm text-muted-foreground'

const tabLabels: Record<EmployeeTab, string> = {
  Current: 'Current',
  Active: 'Active',
  OnboardingInProgress: 'Onboarding',
  OffboardingInProgress: 'Offboarding',
  Inactive: 'Inactive',
}
const tabKeys = Object.keys(tabLabels) as EmployeeTab[]

type Props = Readonly<{
  /** The selected tab from the URL; undefined = Current, the default. */
  status: LifecycleStatus | undefined
  onStatusChange: (status: LifecycleStatus | undefined) => void
  /** The site filter from the URL: '' = all sites, `notAssignedSite` or a site id. */
  site: string
  onSiteChange: (site: string) => void
  /** The dashboard task from the URL. */
  task?: EmployeeTaskSlug
  onRemoveTask: () => void
}>

export function EmployeesPage({ status, onStatusChange, site, onSiteChange, task, onRemoveTask }: Props) {
  const search = useSearchText()
  const tab: EmployeeTab = status ?? 'Current'
  const permissions = useTenants()?.active.permissions
  // Without the task's permission the default list shows, the filter is not named and nothing is requested for it (AC-47.10).
  const wanted = task && employeeTasks[task]
  const focus = wanted && (!wanted.permission || permissions?.includes(wanted.permission)) ? wanted : undefined

  // One unfiltered query (the key the assignment dialog shares): tabs, search and site are applied below, so switching never refetches.
  // A task has its own query: only the server knows who it counts.
  const employees = useQuery({ queryKey: focus ? employeeTaskKey(focus.task) : employeeListKey(), queryFn: () => listEmployees(focus?.task) })
  const all = employees.data ?? noEmployees
  // A site id the active-site list does not know (a stale link) falls back to all sites; the list is the select's own query.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: useCan('sites.read') })
  const siteId = site === '' || site === notAssignedSite || !sites.data || sites.data.some((s) => s.id === site) ? site : ''
  const { rows, counts } = useMemo(
    () => filterEmployees(all, focus ? { tab: 'All', search: search.text, siteId: '' } : { tab, search: search.text, siteId }),
    [all, focus, tab, search.text, siteId],
  )
  const shown = employees.data ? rows.length : undefined

  const tabs: StatusTab[] = tabKeys.map((key) => ({ key, label: tabLabels[key], count: employees.data ? counts[key] : undefined }))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Employees" meta={shown !== undefined && <span className="text-heading text-muted-foreground tabular-nums">{shown}</span>} />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-4">
          {focus ? (
            <FocusBar label={focus.name} count={shown} onRemove={onRemoveTask} />
          ) : (
            <StatusTabs tabs={tabs} value={tab} onChange={(key) => onStatusChange(lifecycleStatuses.find((s) => s === key))} />
          )}
          <div className="my-2 ml-auto flex flex-wrap items-center gap-2">
            <Input type="search" aria-label="Search employees" placeholder="Search name, email or position" className="w-64 max-w-full" {...search.inputProps} />
            {!focus && <EmployeeSiteFilter value={siteId} onChange={onSiteChange} />}
          </div>
        </div>

        <EmployeesContent
          loading={employees.isPending}
          failed={employees.isError}
          onRetry={() => void employees.refetch()}
          total={all.length}
          visible={rows}
          emptyKind={search.text.trim() ? 'search' : siteId ? 'site' : 'status'}
          noSite={siteId === notAssignedSite}
          onRemoveTask={focus ? onRemoveTask : undefined}
        />
      </Card>
    </div>
  )
}

type ContentProps = Readonly<{
  loading: boolean
  failed: boolean
  onRetry: () => void
  total: number
  visible: Employee[]
  emptyKind: 'search' | 'site' | 'status'
  noSite: boolean
  /** Set while a task filter is on. */
  onRemoveTask: (() => void) | undefined
}>

function EmployeesContent({ loading, failed, onRetry, total, visible, emptyKind, noSite, onRemoveTask }: ContentProps) {
  if (loading) return <Loading>Loading employees…</Loading>
  if (failed) {
    return <LoadError message="Could not load the employees. Reload the page to try again." onRetry={onRetry} />
  }
  if (onRemoveTask && total === 0) {
    return (
      <EmptyState
        icon={UserCheck}
        title="Nobody is on this list any more."
        action={
          <Button variant="secondary" onClick={onRemoveTask}>
            Remove filter
          </Button>
        }
      />
    )
  }
  if (total === 0) {
    return <EmptyState icon={UserCheck} title="No employees yet" description="Employees appear here when you activate a worker." />
  }
  if (visible.length > 0) return <EmployeesTable employees={visible} />
  if (emptyKind === 'search') return <p className={messageClass}>No employees match your search.</p>
  const hint = 'Choose another status or site to see more employees.'
  if (emptyKind === 'site') {
    return <EmptyState icon={UserCheck} title={noSite ? 'No employees without a site' : 'No employees at this site'} description={hint} />
  }
  return <EmptyState icon={UserCheck} title="No employees with this status" description={hint} />
}
