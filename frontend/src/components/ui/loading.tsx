import type { ReactNode } from 'react'

type Props = Readonly<{
  /** The text to show; "Loading…" by default. */
  children?: ReactNode
  /** Inline in a panel or a dialog, without the page-sized padding. */
  compact?: boolean
}>

/** The loading state of a list, a detail page or a panel. */
export function Loading({ children = 'Loading…', compact = false }: Props) {
  return <p className={compact ? 'text-sm text-muted-foreground' : 'p-12 text-center text-sm text-muted-foreground'}>{children}</p>
}
