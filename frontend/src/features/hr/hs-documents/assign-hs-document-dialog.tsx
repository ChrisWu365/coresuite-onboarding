import { useQuery, useQueryClient } from '@tanstack/react-query'
import { memo, useCallback, useMemo, useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { employeeListKey, listEmployees, type Employee, type LifecycleStatus } from '@/api/employees-list-api'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { LoadError } from '@/components/ui/load-error'
import { assignHsDocument, employeeHsAcknowledgementsPrefix, type AssignmentResult } from './hs-documents-api'
import { Loading } from '@/components/ui/loading'

/**
 * Employees an H&S document can be assigned to. Mirrors the backend's `HsAcknowledgement.AllowedStatuses()`.
 */
const ELIGIBLE_STATUSES: readonly LifecycleStatus[] = ['OnboardingInProgress', 'Active']

/** Mirrors `AssignHsDocumentValidator.MaxEmployees`; more than this needs "All eligible employees". */
const MAX_SELECTED = 500

/** More than this many explicit employees is refused by the server; the user picks "All" instead. */
export const exceedsLimit = (selectedCount: number) => selectedCount > MAX_SELECTED

type Props = Readonly<{ hsDocumentId: string; title: string; onClose: () => void }>

/** Assigns the current version to chosen employees or to all eligible ones. Closing is blocked while saving. */
export function AssignHsDocumentDialog({ hsDocumentId, title, onClose }: Props) {
  const queryClient = useQueryClient()
  const [mode, setMode] = useState<'selected' | 'all'>('selected')
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set())
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string>()
  const [result, setResult] = useState<AssignmentResult>()
  const employees = useQuery({ queryKey: employeeListKey(), queryFn: () => listEmployees() })
  const eligible = useMemo(() => employees.data?.filter((e) => ELIGIBLE_STATUSES.includes(e.lifecycleStatus)), [employees.data])
  const tooMany = mode === 'selected' && exceedsLimit(selected.size)
  const canSubmit = !saving && !tooMany && (mode === 'all' || selected.size > 0)

  const toggle = useCallback(
    (id: string) =>
      setSelected((current) => {
        const next = new Set(current)
        if (!next.delete(id)) next.add(id)
        return next
      }),
    [],
  )

  // Ticks every listed employee, or clears the ticks when all are already ticked.
  const toggleAll = useCallback(
    (ids: string[]) => setSelected((current) => (ids.every((id) => current.has(id)) ? new Set() : new Set(ids))),
    [],
  )

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: hsDocumentDetailKey(hsDocumentId) }),
      queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey }),
      queryClient.invalidateQueries({ queryKey: employeeHsAcknowledgementsPrefix }),
    ])

  const submit = async () => {
    setSaving(true)
    setError(undefined)
    try {
      setResult(await assignHsDocument(hsDocumentId, mode === 'all' ? 'all' : [...selected]))
      await refresh()
    } catch (failure) {
      setError(errorMessage(failure))
      // A 409 means the document or the employees changed under us: refresh what is behind the dialog.
      if (failure instanceof ApiFieldError && failure.status === 409) void refresh()
    } finally {
      setSaving(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !saving && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Assign H&amp;S document</DialogTitle>
          <DialogDescription>Assigns the current version of {title}. Employees who already have it are skipped.</DialogDescription>
        </DialogHeader>
        {result ? (
          <p role="status" className="text-sm text-body">
            Assigned {result.assignedCount} · {result.alreadyAssignedCount} already assigned
          </p>
        ) : (
          <div className="flex flex-col gap-4">
            <fieldset className="flex gap-4 text-sm">
              <legend className="sr-only">Who to assign</legend>
              <label className="flex items-center gap-2">
                <input type="radio" name="hs-mode" checked={mode === 'selected'} onChange={() => setMode('selected')} />
                Selected employees
              </label>
              <label className="flex items-center gap-2">
                <input type="radio" name="hs-mode" checked={mode === 'all'} onChange={() => setMode('all')} />
                All eligible employees
              </label>
            </fieldset>
            {mode === 'selected' && (
              <EmployeeChoices
                eligible={eligible}
                loading={employees.isPending}
                failed={employees.isError}
                onRetry={() => void employees.refetch()}
                selected={selected}
                onToggle={toggle}
                onToggleAll={toggleAll}
              />
            )}
            {tooMany && (
              <p role="alert" className="text-sm text-danger">
                Select at most {MAX_SELECTED}, or use All
              </p>
            )}
            {error && (
              <p role="alert" className="text-sm text-danger">
                {error}
              </p>
            )}
          </div>
        )}
        <DialogFooter>
          {result ? (
            <Button onClick={onClose}>Close</Button>
          ) : (
            <>
              <Button type="button" variant="secondary" disabled={saving} onClick={onClose}>
                Cancel
              </Button>
              <Button type="button" disabled={!canSubmit} onClick={() => void submit()}>
                {saving ? 'Assigning…' : 'Assign'}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

type ChoicesProps = Readonly<{
  eligible: Employee[] | undefined
  loading: boolean
  failed: boolean
  onRetry: () => void
  selected: ReadonlySet<string>
  onToggle: (id: string) => void
  onToggleAll: (ids: string[]) => void
}>

function EmployeeChoices({ eligible, loading, failed, onRetry, selected, onToggle, onToggleAll }: ChoicesProps) {
  if (loading) return <Loading compact>Loading employees…</Loading>
  if (!eligible) return failed ? <LoadError variant="inline" message="Could not load the employees." onRetry={onRetry} /> : null
  if (eligible.length === 0) return <p className="text-sm text-muted-foreground">No eligible employees.</p>
  return (
    <div className="flex flex-col gap-2">
      <label className="flex items-center gap-2 text-sm font-medium">
        <input
          type="checkbox"
          checked={eligible.every((e) => selected.has(e.id))}
          onChange={() => onToggleAll(eligible.map((e) => e.id))}
        />
        Select all listed
      </label>
      <ul aria-label="Eligible employees" className="flex max-h-64 flex-col gap-1 overflow-y-auto rounded-control border border-border p-2">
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
}: Readonly<{ employee: Employee; checked: boolean; onToggle: (id: string) => void }>) {
  return (
    <li>
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={checked} onChange={() => onToggle(employee.id)} />
        {employee.fullName}
        <span className="text-muted-foreground">{employee.positionTitle}</span>
      </label>
    </li>
  )
})
