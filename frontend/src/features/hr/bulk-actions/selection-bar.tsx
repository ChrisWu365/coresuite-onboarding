import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { some } from './bulk-counts'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import type { SelectAll } from './use-select-all'

type Props = Readonly<{
  shown: boolean
  count: number
  /** How many of the selected are not on the page. */
  away: number
  /** The text of the "select all" button; absent while there is nothing to offer. */
  offer: string | undefined
  all: SelectAll
  /** False while the rows shown are not yet those of the typed search. */
  ready: boolean
  /** The buttons of the actions, before "Clear". */
  actions: ReactNode
  onClear: () => void
}>

/** The bar above a list while somebody is selected (AC-53.2, AC-62.2). */
export function SelectionBar({ shown, count, away, offer, all, ready, actions, onClear }: Props) {
  const elsewhere = away > 0 ? `, ${away} of them not on this page` : ''
  return (
    // Always mounted, so that the first number is announced too.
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
          {offer && (
            <Button variant="ghost" size="sm" disabled={!ready || all.pending} onClick={all.select}>
              {offer}
            </Button>
          )}
          <span className="ml-auto flex flex-wrap gap-2">
            {actions}
            <Button variant="ghost" size="sm" onClick={onClear}>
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
  )
}
