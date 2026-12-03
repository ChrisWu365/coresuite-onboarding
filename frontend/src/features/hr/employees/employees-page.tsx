import { useQuery } from '@tanstack/react-query'
import { UserCheck } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import {
  employeesQueryKey,
  lifecycleStatuses,
  listEmployees,
  type Employee,
  type LifecycleStatus,
} from './employees-api'
import { EmployeesTable } from './employees-table'
import { lifecycleLabel } from './lifecycle-status-badge'

const noEmployees: Employee[] = []
const messageClass = 'p-12 text-center text-sm text-slate-600'

export function EmployeesPage() {
  const [status, setStatus] = useState<LifecycleStatus>()
  const [search, setSearch] = useState('')

  const employees = useQuery({
    queryKey: [...employeesQueryKey, 'list', status ?? 'all'],
    queryFn: () => listEmployees(status),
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
          <StatusFilter value={status} onChange={setStatus} />
        </div>

        <EmployeesContent
          loading={employees.isPending}
          failed={employees.isError}
          total={all.length}
          visible={visible}
          filtered={status !== undefined}
        />
      </section>
    </div>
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
  total: number
  visible: Employee[]
  filtered: boolean
}>

function EmployeesContent({ loading, failed, total, visible, filtered }: ContentProps) {
  if (loading) return <p className={messageClass}>Loading employees…</p>
  if (failed) {
    return (
      <p role="alert" className={`${messageClass} text-rose-700`}>
        Could not load the employees. Reload the page to try again.
      </p>
    )
  }
  if (total === 0) {
    return (
      <div className="flex flex-col items-center gap-3 p-12 text-center">
        <UserCheck className="size-5 text-slate-400" />
        <p className="text-sm font-medium">{filtered ? 'No employees with this status' : 'No employees yet'}</p>
        <p className="max-w-sm text-sm text-slate-600">
          {filtered
            ? 'Choose another status, or "All", to see more employees.'
            : 'Employees appear here when you convert an approved candidate.'}
        </p>
      </div>
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No employees match your search.</p>
  return <EmployeesTable employees={visible} />
}
