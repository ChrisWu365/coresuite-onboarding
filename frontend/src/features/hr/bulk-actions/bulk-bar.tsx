import { useState } from 'react'
import type { EmployeeListQuery } from '@/api/employees-list-api'
import { Button } from '@/components/ui/button'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { SelectionBar } from './selection-bar'
import { useBulkPermissions } from '@/features/hr/shared/use-bulk-permissions'
import { useSelectAll } from './use-select-all'
import { listEmployeeIds } from './bulk-actions-api'
import { DocumentsDialog } from './documents-dialog'
import { LinksDialog } from './links-dialog'
import { SiteDialog } from './site-dialog'

const dialogs = { site: SiteDialog, documents: DocumentsDialog, links: LinksDialog } as const
type Open = Readonly<{ action: keyof typeof dialogs }> & Readonly<{ ids: string[]; opener: HTMLElement }>

type Props = Readonly<{
  selectedIds: readonly string[]
  pageIds: readonly string[]
  total: number
  query: EmployeeListQuery
  ready: boolean
  onAdd: (ids: readonly string[]) => void
  onClear: () => void
  onFocusList: () => void
}>

/** The bar above the list while somebody is selected, and the dialogs it opens (AC-53.2). */
export function BulkBar({ selectedIds, pageIds, total, query, ready, onAdd, onClear, onFocusList }: Props) {
  const may = useBulkPermissions()
  const [open, setOpen] = useState<Open>()
  const selected = new Set(selectedIds)
  const all = useSelectAll(query, selected, onAdd, listEmployeeIds)
  const count = selected.size
  const shown = count > 0 && (may.site || may.hs)
  const wholePage = pageIds.length > 0 && pageIds.every((id) => selected.has(id))
  const offerAll = wholePage && total > pageIds.length && count < MAX_PEOPLE && !all.done && !all.failed
  const offerLabel = total > MAX_PEOPLE ? `Select up to ${MAX_PEOPLE} of ${total}` : `Select all ${total} in this list`
  const Action = open && dialogs[open.action]
  const start = (action: Open['action']) => (event: { currentTarget: HTMLElement }) =>
    setOpen({ action, ids: [...selectedIds], opener: event.currentTarget })
  // AC-53.10: a refused action takes the permission away, and with it the button that opened the dialog.
  const returnFocus = () => {
    if (open?.opener.isConnected) open.opener.focus()
    else onFocusList()
  }
  const clear = () => {
    all.reset()
    onClear()
  }

  return (
    <>
      <SelectionBar
        shown={shown}
        count={count}
        away={count - pageIds.filter((id) => selected.has(id)).length}
        offer={offerAll ? offerLabel : undefined}
        all={all}
        ready={ready}
        onClear={clear}
        actions={
          <>
            {may.site && (
              <Button variant="secondary" size="sm" onClick={start('site')}>
                Assign to a site
              </Button>
            )}
            {may.hs && (
              <>
                <Button variant="secondary" size="sm" onClick={start('documents')}>
                  Assign H&S documents
                </Button>
                <Button variant="secondary" size="sm" onClick={start('links')}>
                  Email H&S links
                </Button>
              </>
            )}
          </>
        }
      />
      {/* Not gated: a refused action takes the permission away, and the dialog still has to say so. */}
      {Action && <Action key={open.action} ids={open.ids} onReturnFocus={returnFocus} onClose={() => setOpen(undefined)} />}
    </>
  )
}
