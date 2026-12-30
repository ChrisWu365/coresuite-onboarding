import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Check } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { employeeChoicesKey, listEmployeeChoices, type LifecycleStatus } from '@/api/employees-list-api'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { useSiteLimited } from '@/components/layout/use-can'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { AssignEmployeeChoices } from './assign-employee-choices'
import { assignHsDocument, employeeHsAcknowledgementsPrefix, type AssignmentResult } from './hs-documents-api'

/**
 * Employees an H&S document can be assigned to. Mirrors the backend's `HsAcknowledgement.AllowedStatuses()`.
 */
const ELIGIBLE_STATUSES: readonly LifecycleStatus[] = ['OnboardingInProgress', 'Active']

/** More than this many explicit employees is refused by the server; the user picks "All" instead. */
export const exceedsLimit = (selectedCount: number) => selectedCount > MAX_PEOPLE

type Props = Readonly<{ hsDocumentId: string; title: string; onClose: () => void }>

/** Assigns the current version to chosen employees or to all eligible ones. Closing is blocked while saving. */
export function AssignHsDocumentDialog({ hsDocumentId, title, onClose }: Props) {
  const queryClient = useQueryClient()
  // AC-55.11: "all" means everyone the member sees.
  const atSites = useSiteLimited() ? ' at your sites' : ''
  const [mode, setMode] = useState<'selected' | 'all'>('selected')
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set())
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string>()
  const [result, setResult] = useState<AssignmentResult>()
  const employees = useQuery({ queryKey: employeeChoicesKey, queryFn: listEmployeeChoices })
  const eligible = useMemo(() => employees.data?.filter((e) => ELIGIBLE_STATUSES.includes(e.lifecycleStatus)), [employees.data])
  const tooMany = mode === 'selected' && exceedsLimit(selected.size)
  const canSubmit = !saving && !tooMany && (mode === 'all' || selected.size > 0)

  const requestClose = useUnsaved(!result && (selected.size > 0 || mode !== 'selected'))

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
    <Dialog open onOpenChange={(open) => !open && !saving && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Assign H&amp;S document</DialogTitle>
          <DialogDescription>Assigns the current version of {title}. Employees who already have it are skipped.</DialogDescription>
        </DialogHeader>
        {result ? (
          <AssignedResult result={result} />
        ) : (
          <div className="flex flex-col gap-4">
            <fieldset className="flex flex-wrap gap-x-5 gap-y-2 text-sm">
              <legend className="sr-only">Who to assign</legend>
              <label className="flex items-center gap-2">
                <input type="radio" name="hs-mode" className="size-4 accent-accent" checked={mode === 'selected'} onChange={() => setMode('selected')} />
                Selected employees
              </label>
              <label className="flex items-center gap-2">
                <input type="radio" name="hs-mode" className="size-4 accent-accent" checked={mode === 'all'} onChange={() => setMode('all')} />
                All eligible employees{atSites}
              </label>
            </fieldset>
            {mode === 'selected' && (
              <AssignEmployeeChoices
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
                Select at most {MAX_PEOPLE}, or use All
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
              <Button type="button" variant="secondary" disabled={saving} onClick={() => requestClose(onClose)}>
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

/** The dialog's result: how many were assigned and, when any were skipped, how many already had the document. */
function AssignedResult({ result }: Readonly<{ result: AssignmentResult }>) {
  const skipped = Number(result.alreadyAssignedCount)
  return (
    <div role="status" className="flex gap-2.5 rounded-control border border-success-border bg-success-soft p-3">
      <Check aria-hidden="true" className="mt-0.5 size-[18px] flex-none text-success" />
      <div>
        <div className="font-semibold text-foreground">Assigned {result.assignedCount}</div>
        {skipped > 0 && <div className="text-[13px] text-body">{skipped} already assigned</div>}
      </div>
    </div>
  )
}
