import { UserCheck } from 'lucide-react'
import type { ReactNode } from 'react'
import type { Employee, EmployeeListQuery, EmployeeSort, LifecycleStatus } from '@/api/employees-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Card } from '@/components/ui/card'
import { FocusBar } from '@/components/ui/focus-bar'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { ListToolbar } from '@/features/hr/shared/list-toolbar'
import { PagedList } from '@/features/hr/shared/paged-list'
import { useBulkPermissions } from '@/features/hr/shared/use-bulk-permissions'
import { useBulkSelection } from '@/features/hr/shared/use-bulk-selection'
import { useSearchText } from '@/features/hr/shared/use-search-text'
import { NoSitesCard, SiteLimitNotice } from '@/features/hr/shared/site-limit'
import { EmployeeSiteFilter } from './employee-site-filter'
import { employeeTabs, tabCounts, tabLabels } from './employee-tabs'
import { lifecycleStatuses } from './employees-api'
import { EmployeesTable } from './employees-table'
import { ImportLink, NoEmployees } from './no-employees'
import { useEmployeeList, type EmployeeListFilters } from './use-employee-list'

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

type Props = EmployeeListFilters &
  Readonly<{
    /** The bulk actions of another feature, shown above the list; with it the list can be ticked. */
    bulkBar?: (context: BulkContext) => ReactNode
    onStatusChange: (status: LifecycleStatus | undefined) => void
    onSiteChange: (site: string) => void
    onRemoveTask: () => void
    onSortChange: (sort: Exclude<EmployeeSort, 'Newest'> | undefined) => void
    onPageChange: (page: number) => void
  }>

export function EmployeesPage({ onStatusChange, onSiteChange, onRemoveTask, onSortChange, onPageChange, bulkBar, ...filters }: Props) {
  const search = useSearchText()
  const { company, limited, focus, siteId, term, tab, query, employees, ready, stale, shown, nobody } = useEmployeeList(filters, search)
  // AC-54.1: the import needs all four.
  const mayImport = useCan('employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read')
  const { data } = employees
  const may = useBulkPermissions()
  const selection = useBulkSelection(bulkBar !== undefined && (may.site || may.hs))
  const tabs: StatusTab[] = employeeTabs.map((key) => ({ key, label: tabLabels[key], count: data && Number(data.counts[tabCounts[key]]), stale }))

  if (limited && Number(company?.siteCount) === 0) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader title="Employees" />
        <NoSitesCard />
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Employees" meta={shown !== undefined && <span className="text-heading text-muted-foreground tabular-nums">{shown}</span>} actions={mayImport && <ImportLink />} />

      {limited && !nobody && <SiteLimitNotice />}

      {/* `overflow-clip`, not the card's `hidden`: `hidden` would make the card the scroll box and the bar would not stick. */}
      <Card id={selection.cardId} tabIndex={-1} className="overflow-clip">
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-4">
          {focus ? (
            <FocusBar label={focus.name} count={shown} onRemove={onRemoveTask} />
          ) : (
            <StatusTabs tabs={tabs} value={tab} onChange={(key) => onStatusChange(lifecycleStatuses.find((s) => s === key))} />
          )}
          <ListToolbar searchLabel="Search employees" inputProps={search.inputProps} sort={filters.sort} sortOptions={sortOptions} onSortChange={onSortChange}>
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
          empty={<NoEmployees site={siteId} counts={Object.values(employees.data?.counts ?? {})} mayImport={mayImport} siteLimited={limited} />}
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
