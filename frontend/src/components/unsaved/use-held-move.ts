import type { ShouldBlockFn } from '@tanstack/react-router'
import { useCallback, useRef } from 'react'
import type { UnsavedStore } from './unsaved-store'

type Action = Parameters<ShouldBlockFn>[0]['action']
type Held = Readonly<{ status: string; action?: Action; proceed?: () => void; reset?: () => void }>

const inHistory = (action: Action | undefined) => action === 'BACK' || action === 'FORWARD' || action === 'GO'

/**
 * Another move arrives while one is held. "Unblocked" means it needs no question (same page, or nothing to guard).
 *
 * A held link or redirect has not touched the address:
 * - unblocked move of either kind: the held one is dropped;
 * - blocked move: the router's question is now about the new move.
 *
 * A held Back or Forward has already moved the address, while the history still counts from the page on screen:
 * - a link or redirect (blocked or not) would be written from the wrong entry, so the held move is undone first and this
 *   resolves when the address is back. A blocked one is then asked about like any other;
 * - an unblocked history move: the held one is "let through", which only reads the address again, where the new one put it;
 * - a blocked history move: the question is now about it, and its distance is counted from the page on screen.
 *
 * A write with `ignoreBlocker` (the lists' search text) never comes here. None can be waiting while a move is held: only a
 * changed form holds one, those on list pages are modal, and leaving the search field writes at once.
 */
function giveWay(held: Held, action: Action, blocks: boolean): Promise<unknown> | undefined {
  if (!inHistory(held.action)) {
    if (!blocks) held.reset?.()
  } else if (!inHistory(action)) {
    // No time limit: undoing returns to the entry of the page on screen, which nothing can have removed (a push comes here
    // first), so `popstate` always follows. History's own listener is older and runs before this one.
    const undone = new Promise((resolve) => window.addEventListener('popstate', resolve, { once: true }))
    held.reset?.()
    return undone
  } else if (!blocks) {
    held.proceed?.()
  }
}

/** The blocker's question "ask about this move?", and what it does to a move that is already held. */
export function useHeldMove(store: UnsavedStore) {
  const waiting = useRef<Held>(undefined)
  const undoing = useRef<Promise<unknown>>(undefined)

  // Only a change of page is guarded: tabs, filters and search text stay on the same page. Except while an activation runs,
  // whose dialog closes with any change of the address.
  const shouldBlockFn = useCallback<ShouldBlockFn>(
    async ({ current, next, action }) => {
      // Read before any wait: a bypass is only sure to last for the tick of the app's `navigate`.
      const moves = current.pathname !== next.pathname || (store.holdsPage() && JSON.stringify(current.search) !== JSON.stringify(next.search))
      const blocks = moves && store.blocks()
      if (blocks) store.hold()
      const held = waiting.current
      if (undoing.current && !inHistory(action)) await undoing.current
      else if (held?.status === 'blocked') {
        const undone = giveWay(held, action, blocks)
        if (undone) {
          waiting.current = undefined
          undoing.current = undone
          await undone
          undoing.current = undefined
        }
      }
      return blocks
    },
    [store],
  )

  /** The provider passes on the blocker's state after every render. */
  const watch = useCallback((held: Held) => {
    waiting.current = held
  }, [])

  return { shouldBlockFn, watch }
}
