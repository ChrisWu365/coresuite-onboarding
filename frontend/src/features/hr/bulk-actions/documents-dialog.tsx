import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { listHsDocuments } from '@/api/hs-documents-list-api'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { MAX_HS_DOCUMENTS } from '@/features/hr/shared/bulk-limits'
import { bulkAssignDocuments } from './bulk-actions-api'
import { some } from './bulk-counts'
import { BulkDialog, type ActionProps } from './bulk-dialog'
import { emailText, type ActionTexts } from './bulk-texts'
import { useBulkFlow } from './use-bulk-flow'

/** What is wrong with the ticks, if anything. */
function choiceError(count: number): string | undefined {
  if (count === 0) return 'Choose at least one document.'
  return count > MAX_HS_DOCUMENTS ? `Choose at most ${MAX_HS_DOCUMENTS} documents.` : undefined
}

export function DocumentsDialog({ ids, onReturnFocus, onClose }: ActionProps) {
  const documents = useQuery({ queryKey: hsDocumentsQueryKey, queryFn: listHsDocuments })
  const [ticked, setTicked] = useState<ReadonlySet<string>>(new Set())
  const [error, setError] = useState<string>()
  const flow = useBulkFlow({ name: 'form' }, { missing: 'A document was not found.', onRefused: () => void documents.refetch() })
  const active = documents.data?.filter((document) => document.isActive)
  // A document deactivated meanwhile is no longer offered and no longer sent.
  const chosen = active?.filter((document) => ticked.has(document.id)).map((document) => document.id) ?? []
  const texts: ActionTexts = {
    confirm: 'Assign to',
    will: `will get ${chosen.length} ${chosen.length === 1 ? 'document' : 'documents'} they do not have yet`,
    did: 'assigned',
    emails: emailText,
    alreadyAssigned: 'Already has them',
  }
  const toggle = (id: string) => {
    const next = new Set(ticked)
    if (!next.delete(id)) next.add(id)
    setTicked(next)
    setError(undefined)
  }
  const submit = () => {
    const wrong = choiceError(chosen.length)
    setError(wrong)
    if (!wrong) flow.check((validateOnly) => bulkAssignDocuments({ employeeIds: ids, hsDocumentIds: chosen, validateOnly }))
  }
  const offered = active !== undefined && active.length > 0

  return (
    <BulkDialog
      title="Assign H&S documents"
      flow={flow}
      texts={texts}
      onReturnFocus={onReturnFocus}
      onClose={onClose}
      changed={ticked.size > 0}
      onCheck={offered ? submit : undefined}
    >
      <p className="text-body">For {some(ids.length)}. Nothing is saved before you have seen the check.</p>
      {documents.isPending && <Loading compact>Loading H&S documents…</Loading>}
      {documents.isError && (
        <LoadError variant="inline" message="Could not load the H&S documents." onRetry={() => void documents.refetch()} />
      )}
      {active?.length === 0 && <p className="text-muted-foreground">No active H&S documents. Add or reactivate one first.</p>}
      {offered && (
        <fieldset className="flex flex-col gap-1">
          <legend className="pb-1.5 font-medium text-foreground">H&S documents</legend>
          {active.map((document) => (
            <label key={document.id} className="flex min-h-9 items-center gap-2">
              <input type="checkbox" className="size-4 accent-accent" checked={ticked.has(document.id)} onChange={() => toggle(document.id)} />
              <span className="min-w-0 flex-1">{document.title}</span>
              {document.isMandatory && <span className="text-xs text-muted-foreground">New workers get it</span>}
            </label>
          ))}
          {error && (
            <p role="alert" className="text-xs font-medium text-danger">
              {error}
            </p>
          )}
        </fieldset>
      )}
    </BulkDialog>
  )
}
