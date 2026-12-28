import { memo } from 'react'
import type { EmployeeChoice as Choice } from '@/api/employees-list-api'
import { cn } from 'cn'
import { Loading } from '@/components/ui/loading'
import { LoadError } from '@/components/ui/load-error'

type Props = Readonly<{
  eligible: Choice[] | undefined
  loading: boolean
  failed: boolean
  onRetry: () => void
  selected: ReadonlySet<string>
  onToggle: (id: string) => void
  onToggleAll: (ids: string[]) => void
}>

/** "Select all listed", the "N of M selected" count and the eligible employees with their position. */
export function AssignEmployeeChoices({ eligible, loading, failed, onRetry, selected, onToggle, onToggleAll }: Props) {
  if (loading) return <Loading compact>Loading employees…</Loading>
  if (!eligible) return failed ? <LoadError variant="inline" message="Could not load the employees." onRetry={onRetry} /> : null
  if (eligible.length === 0) return <p className="text-sm text-muted-foreground">No eligible employees.</p>
  const selectedCount = eligible.filter((e) => selected.has(e.id)).length
  return (
    <div className="flex flex-col gap-2">
      <div className="flex items-center justify-between gap-2">
        <label className="flex items-center gap-2 text-sm font-medium">
          <input
            type="checkbox"
            className="size-4 accent-accent"
            checked={selectedCount === eligible.length}
            onChange={() => onToggleAll(eligible.map((e) => e.id))}
          />
          Select all listed
        </label>
        <span className="text-xs text-muted-foreground tabular-nums">
          {selectedCount} of {eligible.length} selected
        </span>
      </div>
      <ul aria-label="Eligible employees" className="flex max-h-64 flex-col gap-0.5 overflow-y-auto rounded-control border border-border p-1">
        {eligible.map((employee) => (
          <EmployeeChoice key={employee.id} employee={employee} checked={selected.has(employee.id)} onToggle={onToggle} />
        ))}
      </ul>
    </div>
  )
}

// Memoised: ticking one of thousands of employees must not re-render every row.
const EmployeeChoice = memo(function EmployeeChoice({
  employee,
  checked,
  onToggle,
}: Readonly<{ employee: Choice; checked: boolean; onToggle: (id: string) => void }>) {
  return (
    <li className={cn('rounded-[6px] px-2 py-1.5', checked && 'bg-accent-soft')}>
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" className="size-4 accent-accent" checked={checked} onChange={() => onToggle(employee.id)} />
        <span className="flex-1">{employee.fullName}</span>
        <span className="text-[13px] text-muted-foreground">{employee.positionTitle}</span>
      </label>
    </li>
  )
})
