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
  // With nothing listed, or no right to tick, there is no header checkbox.
  const focusList = () => (document.getElementById(headerId) ?? document.getElementById(cardId))?.focus()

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
    /** What the table needs to show its checkboxes; `disabled` while the rows are the previous ones. */
    table: (disabled: boolean): TableSelection | undefined => (canTick ? { ...selection, headerId, disabled } : undefined),
  }
}
