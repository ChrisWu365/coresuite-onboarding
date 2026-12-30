import { TableCell, TableHead } from '@/components/ui/table'

export type TableSelection = Readonly<{
  ids: readonly string[]
  add: (ids: readonly string[]) => void
  remove: (ids: readonly string[]) => void
  /** The header checkbox, so that the focus can be sent to it. */
  headerId: string
  /** The rows shown are not yet those of the typed search, page or filter: they cannot be ticked (AC-53.3). */
  disabled: boolean
}>

type TickProps = Readonly<{
  label: string
  checked: boolean
  partly?: boolean
  disabled: boolean
  id?: string
  onChange: () => void
}>

// The label fills the cell, so the whole cell ticks and never opens the row (AC-53.4). The spacer keeps it 44 x 44 px.
function Tick({ label, checked, partly = false, disabled, id, onChange }: TickProps) {
  return (
    <>
      <span aria-hidden="true" className="block size-11" />
      <label className="absolute inset-0 flex cursor-pointer items-center justify-center">
        <input
          // No attribute exists for "partly ticked": it is set on the element.
          ref={(element) => {
            if (element) element.indeterminate = partly
          }}
          id={id}
          type="checkbox"
          aria-label={label}
          className="size-4 accent-accent"
          checked={checked}
          disabled={disabled}
          onChange={onChange}
        />
      </label>
    </>
  )
}

type PageCellProps = Readonly<{
  selection: TableSelection
  /** The rows of the page that can be ticked. */
  pageIds: string[]
  label?: string
}>

export function SelectPageCell({ selection, pageIds, label = 'Select everyone on this page' }: PageCellProps) {
  const selected = new Set(selection.ids)
  const here = pageIds.filter((id) => selected.has(id)).length
  const all = pageIds.length > 0 && here === pageIds.length
  return (
    <TableHead className="relative w-11 p-0">
      <Tick
        label={label}
        checked={all}
        partly={here > 0 && !all}
        disabled={selection.disabled}
        id={selection.headerId}
        onChange={() => (all ? selection.remove(pageIds) : selection.add(pageIds))}
      />
    </TableHead>
  )
}

export function SelectRowCell({ selection, id, name }: Readonly<{ selection: TableSelection; id: string; name: string }>) {
  const checked = selection.ids.includes(id)
  return (
    <TableCell className="relative w-11 p-0">
      <Tick label={`Select ${name}`} checked={checked} disabled={selection.disabled} onChange={() => (checked ? selection.remove([id]) : selection.add([id]))} />
    </TableCell>
  )
}
