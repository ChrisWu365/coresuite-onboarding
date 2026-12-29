import type { ReactNode } from 'react'
import { NoAccess } from './withheld'
import { RevealToggle, ShowFailure } from './reveal-toggle'
import type { Shown } from './use-shown'

type Props = Readonly<{
  title: string
  /** "compact" is for a narrow side panel: one column, labels beside the values. */
  compact?: boolean
  /** The card's Show / Hide (AC-41.2); omitted when there is nothing to show or the group is withheld. */
  show?: Shown<unknown>
  /** Names the Show button for screen readers ("tax and bank details"). */
  what?: string
  /** Replaces the whole group with the withheld note. */
  noAccess?: boolean
  /** Replaces the fields with one sentence (nothing was recorded). */
  empty?: string
  /** Beside the title (a "Read-only" badge) and at the end of the title row (the group's Edit). */
  badge?: ReactNode
  action?: ReactNode
  /** Sits below the fields (a withheld part of an otherwise visible group). */
  after?: ReactNode
  children?: ReactNode
}>

/** A titled group of fields with its own Show / Hide, the loading and failure states of a Show (AC-41.6) and the withheld note (AC-31.13). */
export function DetailGroup({ title, compact = false, show, what = title.toLowerCase(), noAccess = false, empty, badge, action, after, children }: Props) {
  const fields = empty ? (
    <p className="text-[13px] text-muted-foreground">{empty}</p>
  ) : (
    <dl className={compact ? 'flex flex-col' : 'grid gap-4 sm:grid-cols-2 lg:grid-cols-3'}>{children}</dl>
  )
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <h3 className="text-sm font-semibold text-foreground">{title}</h3>
          {badge}
        </div>
        <div className="flex items-center gap-1">
          {show && !noAccess && <RevealToggle what={what} shown={show} />}
          {action}
        </div>
      </div>
      {noAccess ? <NoAccess /> : fields}
      {after}
      {show && <ShowFailure shown={show} />}
    </section>
  )
}
