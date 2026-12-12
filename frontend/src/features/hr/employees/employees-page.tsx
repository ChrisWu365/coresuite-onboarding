import { useQuery } from '@tanstack/react-query'
import { UserCheck } from 'lucide-react'
import { useMemo, useState } from 'react'
import { employeeListKey, listEmployees, type Employee, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { NativeSelect } from '@/components/ui/native-select'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { lifecycleStatuses } from './employees-api'
import { EmployeesTable } from './employees-table'
import { statusLabel } from '@/features/hr/shared/status-badge'
import { Loading } from '@/components/ui/loading'

const noEmployees: Employee[] = []
const messageClass = 'p-12 text-center text-sm text-muted-foreground'

export function EmployeesPage() {
  const [status, setStatus] = useState<LifecycleStatus>()
  const [siteId, setSiteId] = useState('')
  const [search, setSearch] = useState('')

  const employees = useQuery({
    queryKey: employeeListKey(status, siteId),
    queryFn: () => listEmployees(status, siteId || undefined),
  })

  const all = employees.data ?? noEmployees
  const visible = useMemo(() => {
    const term = search.trim().toLowerCase()
    if (!term) return all
    return all.filter((e) => `${e.fullName}\n${e.email}\n${e.positionTitle}`.toLowerCase().includes(term))
  }, [all, search])

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="Employees" />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-5">
          <StatusFilter value={status} onChange={setStatus} />
          <div className="my-2 ml-auto flex flex-wrap items-center gap-2">
            <Input
              type="search"
              aria-label="Search employees"
              placeholder="Search by name, email or position"
              className="max-w-xs"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
            <SiteFilter value={siteId} onChange={setSiteId} />
          </div>
        </div>

        <EmployeesContent
          loading={employees.isPending}
          failed={employees.isError}
          onRetry={() => void employees.refetch()}
          total={all.length}
          visible={visible}
          filtered={siteId ? 'site' : status === undefined ? undefined : 'status'}
        />
      </Card>
    </div>
  )
}

function SiteFilter({ value, onChange }: Readonly<{ value: string; onChange: (siteId: string) => void }>) {
  // Same query as the Sites page's default list: active sites only.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false) })
  return (
    <NativeSelect
      aria-label="Filter by site"
      className="w-auto"
      value={value}
      onChange={(event) => onChange(event.target.value)}
    >
      <option value="">All sites</option>
      {sites.data?.map((site) => (
        <option key={site.id} value={site.id}>
          {site.name}
        </option>
      ))}
    </NativeSelect>
  )
}

const allKey = 'all'
const tabs: StatusTab[] = [
  { key: allKey, label: 'All' },
  ...lifecycleStatuses.map((s) => ({ key: s, label: statusLabel('employee', s) })),
]

type FilterProps = Readonly<{ value: LifecycleStatus | undefined; onChange: (status: LifecycleStatus | undefined) => void }>

function StatusFilter({ value, onChange }: FilterProps) {
  return <StatusTabs tabs={tabs} value={value ?? allKey} onChange={(key) => onChange(lifecycleStatuses.find((s) => s === key))} />
}

type ContentProps = Readonly<{
  loading: boolean
  failed: boolean
  onRetry: () => void
  total: number
  visible: Employee[]
  filtered: 'status' | 'site' | undefined
}>

const emptyStates = {
  site: { title: 'No employees at this site', hint: 'Choose another status or site, or "All", to see more employees.' },
  status: { title: 'No employees with this status', hint: 'Choose another status or site, or "All", to see more employees.' },
  none: { title: 'No employees yet', hint: 'Employees appear here when you activate a worker.' },
} as const

function EmployeesContent({ loading, failed, onRetry, total, visible, filtered }: ContentProps) {
  if (loading) return <Loading>Loading employees…</Loading>
  if (failed) {
    return (
      <LoadError
        message="Could not load the employees. Reload the page to try again."
        onRetry={onRetry}
      />
    )
  }
  if (total === 0) {
    const emptyText = emptyStates[filtered ?? 'none']
    return <EmptyState icon={UserCheck} title={emptyText.title} description={emptyText.hint} />
  }
  if (visible.length === 0) return <p className={messageClass}>No employees match your search.</p>
  return <EmployeesTable employees={visible} />
}
