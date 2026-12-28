import { useBlocker } from '@tanstack/react-router'
import { useCallback, useEffect, useLayoutEffect, useState, useSyncExternalStore, type ReactNode } from 'react'
import { onPageEnding } from '@/lib/page-ending'
import { UnsavedContext } from './unsaved-context'
import { createUnsavedStore } from './unsaved-store'
import { useHeldMove } from './use-held-move'
import { useQuestion } from './use-question'

/** The one guard of the app, at the root route: the only `useBlocker` and the only "Discard changes?" question. */
export function UnsavedProvider({ children }: Readonly<{ children: ReactNode }>) {
  const [store] = useState(createUnsavedStore)
  const { changed, asked, wording } = useSyncExternalStore(store.subscribe, store.snapshot)

  const { shouldBlockFn, watch } = useHeldMove(store)
  const enableBeforeUnload = useCallback(() => store.changed(), [store])
  const blocked = useBlocker({ shouldBlockFn, enableBeforeUnload, withResolver: true })
  const { status, proceed, reset } = blocked
  useLayoutEffect(() => watch(blocked))

  // The form went away while a navigation was held: let it through, never leave it pending.
  useEffect(() => {
    if (status === 'blocked' && !changed) proceed()
  }, [status, changed, proceed])

  useEffect(() => onPageEnding(() => store.end()), [store])
  useEffect(() => {
    const revive = (event: PageTransitionEvent) => {
      if (event.persisted) store.revive()
    }
    window.addEventListener('pageshow', revive)
    return () => window.removeEventListener('pageshow', revive)
  }, [store])

  const held = status === 'blocked' && changed
  const needed = held || asked !== undefined
  const keep = () => {
    store.keep()
    reset?.()
  }
  const discard = () => {
    if (!held) return store.discard()
    store.keep()
    proceed?.()
  }
  const question = useQuestion(changed, needed, { returnFocus: asked?.returnFocus, wording, onKeep: keep, onDiscard: discard })
  return (
    <UnsavedContext value={store}>
      {children}
      {question}
    </UnsavedContext>
  )
}
