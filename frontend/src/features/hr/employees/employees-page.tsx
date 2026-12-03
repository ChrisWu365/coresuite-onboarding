import { useQuery } from '@tanstack/react-query'
import { UserCheck } from 'lucide-react'
import { useMemo, useState } from 'react'
import { employeeListKey, listEmployees, type Employee, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/features/hr/shared/load-error'
import { lifecycleStatuses } from './employees-api'
import { EmployeesTable } from './employees-table'
import { lifecycleLabel } from './lifecycle-status-badge'

const noEmployees: Employee[] = []
const messageClass = 'p-12 text-center text-sm text-slate-600'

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
      <h1 className="text-lg font-semibold">Employees</h1>

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        <div className="flex flex-wrap items-center gap-4 border-b border-slate-200/80 p-3">
          <Input
            type="search"
            aria-label="Search employees"
            placeholder="Search by name, email or position"
            className="max-w-xs"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          <SiteFilter value={siteId} onChange={setSiteId} />
          <StatusFilter value={status} onChange={setStatus} />
        </div>

        <EmployeesContent
          loading={employees.isPending}
          failed={employees.isError}
          onRetry={() => void employees.refetch()}
          total={all.length}
          visible={visible}
          filtered={siteId ? 'site' : status === undefined ? undefined : 'status'}
        />
      </section>
    </div>
  )
}

function SiteFilter({ value, onChange }: Readonly<{ value: string; onChange: (siteId: string) => void }>) {
  // Same query as the Sites page's default list: active sites only.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false) })
  return (
    <select
      aria-label="Filter by site"
      className="h-8 rounded-lg border border-input bg-transparent px-2 text-sm"
      value={value}
      onChange={(event) => onChange(event.target.value)}
    >
      <option value="">All sites</option>
      {sites.data?.map((site) => (
        <option key={site.id} value={site.id}>
          {site.name}
        </option>
      ))}
    </select>
  )
}

type FilterProps = Readonly<{ value: LifecycleStatus | undefined; onChange: (status: LifecycleStatus | undefined) => void }>

function StatusFilter({ value, onChange }: FilterProps) {
  const pills: { key: string; label: string; status: LifecycleStatus | undefined }[] = [
    { key: 'all', label: 'All', status: undefined },
    ...lifecycleStatuses.map((s) => ({ key: s, label: lifecycleLabel(s), status: s })),
  ]
  return (
    <div role="group" aria-label="Filter by status" className="ml-auto flex flex-wrap gap-1.5">
      {pills.map((pill) => (
        <Button
          key={pill.key}
          type="button"
          size="sm"
          variant={pill.status === value ? 'default' : 'outline'}
          aria-pressed={pill.status === value}
          onClick={() => onChange(pill.status)}
        >
          {pill.label}
        </Button>
      ))}
    </div>
  )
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
  none: { title: 'No employees yet', hint: 'Employees appear here when you convert an approved candidate.' },
} as const

function EmployeesContent({ loading, failed, onRetry, total, visible, filtered }: ContentProps) {
  if (loading) return <p className={messageClass}>Loading employees…</p>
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
    return (
      <div className="flex flex-col items-center gap-3 p-12 text-center">
        <UserCheck className="size-5 text-slate-400" />
        <p className="text-sm font-medium">{emptyText.title}</p>
        <p className="max-w-sm text-sm text-slate-600">{emptyText.hint}</p>
      </div>
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No employees match your search.</p>
  return <EmployeesTable employees={visible} />
}
