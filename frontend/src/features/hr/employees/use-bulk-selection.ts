import { useId } from 'react'
import { useBulkPermissions } from '@/features/hr/shared/use-bulk-permissions'
import type { TableSelection } from './selection-cells'
import { useSelection } from './use-selection'

/** The list's side of the bulk actions: who is ticked, whether the list can be, and where the focus goes back to. */
export function useBulkSelection(hasActions: boolean) {
  const selection = useSelection()
  const headerId = useId()
  const cardId = useId()
  const may = useBulkPermissions()
  const canTick = hasActions && (may.site || may.hs)
  // With nothing listed, or no right to tick, there is no header checkbox; while the list loads it cannot take the focus.
  const focusList = () => {
    const header = document.getElementById(headerId)
    const target = header?.matches(':enabled') ? header : document.getElementById(cardId)
    target?.focus()
  }

  return {
    ids: selection.ids,
    add: selection.add,
    cardId,
    focusList,
    /** AC-53.2 */
    clear: () => {
      selection.clear()
      focusList()
    },
    /** What the table needs to show its checkboxes; `disabled` until the rows are those of the search typed. */
    table: (disabled: boolean): TableSelection | undefined => (canTick ? { ...selection, headerId, disabled } : undefined),
  }
}
