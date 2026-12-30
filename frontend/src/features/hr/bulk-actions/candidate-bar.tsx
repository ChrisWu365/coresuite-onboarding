import { useState } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { SelectionBar } from './selection-bar'
import { useSelectAll } from './use-select-all'
import { listReadyIds, type ReadyListQuery } from './activation-api'
import { ActivateDialog } from './activate-dialog'

type Props = Readonly<{
  selectedIds: readonly string[]
  /** Everyone on the page, and those of them who can be ticked. */
  pageIds: readonly string[]
  tickableIds: readonly string[]
  /** How many are ready to activate in the whole list. */
  readyTotal: number
  query: ReadyListQuery
  ready: boolean
  onAdd: (ids: readonly string[]) => void
  onRemove: (ids: readonly string[]) => void
  onClear: () => void
  onFocusList: () => void
}>

type Open = Readonly<{ ids: string[]; opener: HTMLElement }>

/** The bar above the candidate list while somebody is selected, and the activation it opens (AC-62.2). */
export function CandidateBar({ selectedIds, pageIds, tickableIds, readyTotal, query, ready, onAdd, onRemove, onClear, onFocusList }: Props) {
  const may = useCan('candidates.manage', 'sensitive_data.read')
  const [open, setOpen] = useState<Open>()
  const selected = new Set(selectedIds)
  const all = useSelectAll(query, selected, onAdd, listReadyIds)
  const count = selected.size
  const ticked = tickableIds.filter((id) => selected.has(id)).length
  // AC-62.4: every ready person of the page is ticked and the list has more.
  const wholePage = tickableIds.length > 0 && ticked === tickableIds.length
  const offerAll = wholePage && readyTotal > tickableIds.length && count < MAX_PEOPLE && !all.done && !all.failed
  const offer = readyTotal > MAX_PEOPLE ? `Select up to ${MAX_PEOPLE} of ${readyTotal}` : `Select all ${readyTotal} ready to activate`

  // The button that opened the dialog goes with the bar, when nobody is selected any more or the permission is gone.
  const returnFocus = () => {
    if (open?.opener.isConnected) open.opener.focus()
    else onFocusList()
  }

  return (
    <>
      <SelectionBar
        shown={count > 0 && may}
        count={count}
        away={count - pageIds.filter((id) => selected.has(id)).length}
        offer={offerAll ? offer : undefined}
        all={all}
        ready={ready}
        onClear={() => {
          all.reset()
          onClear()
        }}
        actions={
          <Button size="sm" onClick={(event) => setOpen({ ids: [...selectedIds], opener: event.currentTarget })}>
            Activate
          </Button>
        }
      />
      {/* Not gated: a refused activation takes the permission away, and the dialog still has to say so. */}
      {open && <ActivateDialog ids={open.ids} onLeave={onRemove} onReturnFocus={returnFocus} onClose={() => setOpen(undefined)} />}
    </>
  )
}
