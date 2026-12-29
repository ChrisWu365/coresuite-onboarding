import { useState } from 'react'
import type { EmployeeListQuery } from '@/api/employees-list-api'
import { Button } from '@/components/ui/button'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { useBulkPermissions } from '@/features/hr/shared/use-bulk-permissions'
import { some } from './bulk-texts'
import { DocumentsDialog } from './documents-dialog'
import { LinksDialog } from './links-dialog'
import { SiteDialog } from './site-dialog'
import { useSelectAll } from './use-select-all'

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
  const all = useSelectAll(query, selected, onAdd)
  const count = selected.size
  const away = count - pageIds.filter((id) => selected.has(id)).length
  const shown = count > 0 && (may.site || may.hs)
  const wholePage = pageIds.length > 0 && pageIds.every((id) => selected.has(id))
  const offerAll = wholePage && total > pageIds.length && count < MAX_PEOPLE && !all.done && !all.failed
  const elsewhere = away > 0 ? `, ${away} of them not on this page` : ''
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
      {/* Always mounted, so that the first number is announced too. */}
      <div
        role={shown ? 'region' : undefined}
        aria-label={shown ? 'Selection' : undefined}
        className={shown ? 'sticky top-0 z-10 flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-border bg-accent-soft px-4 py-2.5' : 'sr-only'}
      >
        <span role="status" className="font-semibold text-foreground">
          {shown ? `${some(count)} selected${elsewhere}` : ''}
        </span>
        {shown && (
          <>
            {offerAll && (
              <Button variant="ghost" size="sm" disabled={!ready || all.pending} onClick={all.select}>
                {total > MAX_PEOPLE ? `Select up to ${MAX_PEOPLE} of ${total}` : `Select all ${total} in this list`}
              </Button>
            )}
            <span className="ml-auto flex flex-wrap gap-2">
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
              <Button variant="ghost" size="sm" onClick={clear}>
                Clear
              </Button>
            </span>
            {count >= MAX_PEOPLE && <span className="basis-full text-body">{MAX_PEOPLE} people are the most you can select at once.</span>}
            {all.failed && (
              <span role="alert" className="flex basis-full flex-wrap items-center gap-2 font-medium text-danger">
                Could not select everyone. Nothing was added.
                <Button variant="secondary" size="sm" disabled={!ready} onClick={all.select}>
                  Retry
                </Button>
              </span>
            )}
          </>
        )}
      </div>
      {/* Not gated: a refused action takes the permission away, and the dialog still has to say so. */}
      {Action && <Action key={open.action} ids={open.ids} onReturnFocus={returnFocus} onClose={() => setOpen(undefined)} />}
    </>
  )
}
