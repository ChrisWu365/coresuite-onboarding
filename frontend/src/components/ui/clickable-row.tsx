import type { ComponentProps, MouseEvent } from 'react'
import { cn } from 'cn'
import { TableRow } from './table'

const controls = 'a, button, input, select, textarea, label, [role="menu"], [role="menuitem"], [role="switch"], [role="checkbox"]'

/** True for a click that means "open this row": not on a control of its own, not the end of a text selection. */
function opensRow(event: MouseEvent<HTMLElement>): boolean {
  const target = event.target as Element
  // A dialog or menu rendered in a portal still bubbles through React: only clicks inside the row's own markup count.
  if (!event.currentTarget.contains(target) || target.closest(controls)) return false
  if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey) return false
  return !globalThis.getSelection()?.toString()
}

/**
 * A table row that opens its record on a click anywhere (AC-47.17). No role and no tab stop: the name link in the row is the
 * keyboard's way, and it stays a real link for a new tab.
 */
export function ClickableRow({ onOpen, className, ...props }: Omit<ComponentProps<typeof TableRow>, 'onClick'> & { onOpen: () => void }) {
  return <TableRow {...props} className={cn('cursor-pointer', className)} onClick={(event) => opensRow(event) && onOpen()} />
}
