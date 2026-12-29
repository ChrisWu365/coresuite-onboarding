import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { UserCheck } from 'lucide-react'
import type { ReactNode } from 'react'
import { employeeListKey, listEmployees, type Employee, type EmployeeListQuery, type EmployeeSort, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useTenants } from '@/components/layout/tenant-context'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { FocusBar } from '@/components/ui/focus-bar'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { asked } from '@/features/hr/shared/list-counts'
import { ListToolbar } from '@/features/hr/shared/list-toolbar'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { PagedList } from '@/features/hr/shared/paged-list'
import { useSearchText } from '@/features/hr/shared/use-search-text'
import { EmployeeSiteFilter } from './employee-site-filter'
import { employeeTabs, tabCounts, tabLabels, tabQuery, type EmployeeTab } from './employee-tabs'
import { employeeTasks, type EmployeeTaskSlug } from './employee-tasks'
import { lifecycleStatuses } from './employees-api'
import { EmployeesTable } from './employees-table'
import { useBulkSelection } from './use-bulk-selection'

const sortOptions = [
  ['', 'Newest first'],
  ['Name', 'Name'],
  ['StartDate', 'Start date, latest first'],
] as const

/** What the bulk actions need to know about the selection and the list shown. */
export type BulkContext = Readonly<{
  selectedIds: readonly string[]
  pageIds: readonly string[]
  /** Everyone the list shown has, on all its pages. */
  total: number
  /** The filters, search and order of the list shown. */
  query: EmployeeListQuery
  /** False while the typed search is not sent yet or the rows shown are the previous ones. */
  ready: boolean
  onAdd: (ids: readonly string[]) => void
  onClear: () => void
  /** Sends the focus back to the list, when what had it is gone. */
  onFocusList: () => void
}>

type Props = Readonly<{
  /** The bulk actions of another feature, shown above the list; with it the list can be ticked. */
  bulkBar?: (context: BulkContext) => ReactNode
  /** The selected tab from the URL; undefined = Current, the default. */
  status: LifecycleStatus | undefined
  onStatusChange: (status: LifecycleStatus | undefined) => void
  /** The site filter from the URL: '' = all sites, `notAssignedSite` or a site id. */
  site: string
  onSiteChange: (site: string) => void
  /** The dashboard task from the URL. */
  task?: EmployeeTaskSlug
  onRemoveTask: () => void
  /** undefined = newest first. */
  sort: Exclude<EmployeeSort, 'Newest'> | undefined
  onSortChange: (sort: Exclude<EmployeeSort, 'Newest'> | undefined) => void
  page: number
  onPageChange: (page: number) => void
}>

export function EmployeesPage({ status, onStatusChange, site, onSiteChange, task, onRemoveTask, sort, onSortChange, page, onPageChange, bulkBar }: Props) {
  const search = useSearchText()
  const term = search.committed.trim()
  const tab: EmployeeTab = status ?? 'Current'
  const permissions = useTenants()?.active.permissions
  // Without the task's permission the default list shows, the filter is not named and nothing is requested for it (AC-47.10).
  const wanted = task && employeeTasks[task]
  const focus = wanted && (!wanted.permission || permissions?.includes(wanted.permission)) ? wanted : undefined

  // A site id the active-site list does not know (a stale link) means all sites, so the list waits for that list. Without
  // `sites.read`, or when the list cannot be loaded, the id is sent as it is. A task ignores the site.
  const canReadSites = useCan('sites.read')
  // AC-54.1: the import needs all four.
  const mayImport = useCan('employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read')
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: canReadSites })
  const isId = !focus && site !== '' && site !== notAssignedSite
  const siteId = isId && sites.data && !sites.data.some((s) => s.id === site) ? '' : site

  const query = {
    ...(focus ? { task: focus.task } : tabQuery(tab, siteId)),
    search: term || undefined,
    sort,
    page: page > 1 ? page : undefined,
  }
  const countsFor = JSON.stringify(focus ? [term, focus.task] : [term, siteId])
  // A task is the one named filter here, and the counts already depend on it.
  const totalFor = countsFor
  const employees = useQuery({
    queryKey: employeeListKey(query),
    queryFn: () => asked(listEmployees(query), { countsFor, totalFor }),
    placeholderData: keepPreviousData,
    enabled: !(isId && canReadSites && sites.isPending),
  })

  const { data } = employees
  const selection = useBulkSelection(bulkBar !== undefined)
  // The rows are those of the text typed. A click on a box takes the focus out of the field, which sends the search at once: a
  // box that was still on would then act on the previous rows, or lose the click.
  const ready = !employees.isPlaceholderData && search.text.trim() === term
  const stale = data?.countsFor !== countsFor
  // The selected tab's count; under a task, everything the task lists.
  let shown: number | undefined
  if (focus) shown = data?.totalFor === totalFor ? Number(data.totalCount) : undefined
  else if (data && !stale) shown = Number(data.counts[tabCounts[tab]])
  const tabs: StatusTab[] = employeeTabs.map((key) => ({ key, label: tabLabels[key], count: data && Number(data.counts[tabCounts[key]]), stale }))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Employees" meta={shown !== undefined && <span className="text-heading text-muted-foreground tabular-nums">{shown}</span>} actions={mayImport && <ImportLink />} />

      {/* `overflow-clip`, not the card's `hidden`: `hidden` would make the card the scroll box and the bar would not stick. */}
      <Card id={selection.cardId} tabIndex={-1} className="overflow-clip">
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-4">
          {focus ? (
            <FocusBar label={focus.name} count={shown} onRemove={onRemoveTask} />
          ) : (
            <StatusTabs tabs={tabs} value={tab} onChange={(key) => onStatusChange(lifecycleStatuses.find((s) => s === key))} />
          )}
          <ListToolbar searchLabel="Search employees" inputProps={search.inputProps} sort={sort} sortOptions={sortOptions} onSortChange={onSortChange}>
            {!focus && <EmployeeSiteFilter value={siteId} onChange={onSiteChange} />}
          </ListToolbar>
        </div>

        {bulkBar?.({
          selectedIds: selection.ids,
          pageIds: data?.items.map((employee) => employee.id) ?? [],
          total: Number(data?.totalCount ?? 0),
          query,
          ready,
          onAdd: selection.add,
          onClear: selection.clear,
          onFocusList: selection.focusList,
        })}

        <PagedList
          noun="employees"
          icon={UserCheck}
          query={employees}
          typing={search.text.trim() !== term}
          onPageChange={onPageChange}
          searching={term !== ''}
          onRemoveFilter={focus ? onRemoveTask : undefined}
          empty={<NoEmployees site={siteId} counts={Object.values(employees.data?.counts ?? {})} mayImport={mayImport} />}
        >
          {(items: Employee[]) => (
            <EmployeesTable
              employees={items}
              selection={selection.table(!ready)}
            />
          )}
        </PagedList>
      </Card>
    </div>
  )
}

function ImportLink({ size }: Readonly<{ size?: 'sm' }>) {
  return (
    <Button asChild variant="secondary" size={size}>
      <Link to="/app/employees/import">Import employees</Link>
    </Button>
  )
}

/** Nothing to list and no search or task: an empty company, or nobody for this tab and site. */
function NoEmployees({ site, counts, mayImport }: Readonly<{ site: string; counts: (number | string)[]; mayImport: boolean }>) {
  if (!site && counts.every((count) => Number(count) === 0)) {
    const description = mayImport
      ? 'Employees appear here when you activate a worker, or when you import the people who already work for you.'
      : 'Employees appear here when you activate a worker.'
    return <EmptyState icon={UserCheck} title="No employees yet" description={description} action={mayImport && <ImportLink size="sm" />} />
  }
  const hint = 'Choose another status or site to see more employees.'
  if (site) {
    return <EmptyState icon={UserCheck} title={site === notAssignedSite ? 'No employees without a site' : 'No employees at this site'} description={hint} />
  }
  return <EmptyState icon={UserCheck} title="No employees with this status" description={hint} />
}
