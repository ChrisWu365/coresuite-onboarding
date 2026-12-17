import { useQuery } from '@tanstack/react-query'
import { UserCheck } from 'lucide-react'
import { useMemo, useState } from 'react'
import { employeeListKey, listEmployees, type Employee, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { filterEmployees, type EmployeeTab } from './employee-filter'
import { EmployeeSiteFilter } from './employee-site-filter'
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
}>

export function EmployeesPage({ status, onStatusChange, site, onSiteChange }: Props) {
  const [search, setSearch] = useState('')
  const tab: EmployeeTab = status ?? 'Current'

  // One unfiltered query (the key the assignment dialog shares): tabs, search and site are applied below, so switching never refetches.
  const employees = useQuery({ queryKey: employeeListKey(), queryFn: () => listEmployees() })
  const all = employees.data ?? noEmployees
  // A site id the active-site list does not know (a stale link) falls back to all sites; the list is the select's own query.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: useCan('sites.read') })
  const siteId = site === '' || site === notAssignedSite || !sites.data || sites.data.some((s) => s.id === site) ? site : ''
  const { rows, counts } = useMemo(() => filterEmployees(all, { tab, search, siteId }), [all, tab, search, siteId])

  const tabs: StatusTab[] = tabKeys.map((key) => ({ key, label: tabLabels[key], count: employees.data ? counts[key] : undefined }))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Employees" meta={employees.data && <span className="text-heading text-muted-foreground tabular-nums">{all.length}</span>} />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-4">
          <StatusTabs tabs={tabs} value={tab} onChange={(key) => onStatusChange(lifecycleStatuses.find((s) => s === key))} />
          <div className="my-2 ml-auto flex flex-wrap items-center gap-2">
            <Input
              type="search"
              aria-label="Search employees"
              placeholder="Search name, email or position"
              className="w-64 max-w-full"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
            <EmployeeSiteFilter value={siteId} onChange={onSiteChange} />
          </div>
        </div>

        <EmployeesContent
          loading={employees.isPending}
          failed={employees.isError}
          onRetry={() => void employees.refetch()}
          total={all.length}
          visible={rows}
          emptyKind={search.trim() ? 'search' : siteId ? 'site' : 'status'}
          noSite={siteId === notAssignedSite}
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
}>

function EmployeesContent({ loading, failed, onRetry, total, visible, emptyKind, noSite }: ContentProps) {
  if (loading) return <Loading>Loading employees…</Loading>
  if (failed) {
    return <LoadError message="Could not load the employees. Reload the page to try again." onRetry={onRetry} />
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
