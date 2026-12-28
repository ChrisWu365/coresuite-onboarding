import { Button } from './button'

type Props = Readonly<{
  /** The filter's name, e.g. "Work visa expired". */
  label: string
  /** The rows shown; absent while they load. */
  count: number | undefined
  onRemove: () => void
}>

/** Takes the place of a list's tabs while one named filter is on, so the rows are exactly the ones it names (AC-47.7). */
export function FocusBar({ label, count, onRemove }: Props) {
  return (
    <div className="flex min-h-12 flex-wrap items-center gap-x-3 gap-y-2">
      <p role="status" className="inline-flex h-8 items-center rounded-full border border-info-border bg-accent-soft px-3 text-sm font-semibold text-accent">
        {count === undefined ? label : `${label} · ${count}`}
      </p>
      <Button variant="ghost" size="sm" onClick={onRemove}>
        Remove filter
      </Button>
    </div>
  )
}
