import { useRouter, useRouterState } from '@tanstack/react-router'
import { useCallback, useEffect, useRef, useState } from 'react'

declare module '@tanstack/react-router' {
  interface HistoryState {
    /** The list's search text. In the history entry, not the URL: it often holds a name or an email address (AC-47.16). */
    search?: string
  }
}

// Browsers limit how often history may be replaced (Safari: 100 times in 30 seconds).
const writeDelay = 300

/**
 * The search text of a list, kept in its history entry so reload and Back bring it back. The entry is replaced, never pushed.
 * The write waits for a pause in typing, and happens at once when the field loses focus, which is before a click elsewhere
 * navigates. A filter change on the same page must keep the entry's state (`state: true`).
 *
 * `text` is what is typed; `committed` is what has been written after the pause, for a list the server searches. Writing a
 * changed text also drops the URL's `page`: a new search starts at page 1.
 */
export function useSearchText() {
  const router = useRouter()
  const index = useRouterState({ select: (state) => state.location.state.__TSR_index })
  const stored = useRouterState({ select: (state) => state.location.state.search ?? '' })
  const [entry, setEntry] = useState({ index, text: stored })
  // Back or forward within the same list shows that entry's text.
  if (entry.index !== index) setEntry({ index, text: stored })
  const pending = useRef<{ timer: number; write: () => void }>(undefined)

  const flush = useCallback(() => {
    if (!pending.current) return
    clearTimeout(pending.current.timer)
    pending.current.write()
    pending.current = undefined
    // The history queues its write for a microtask; a page that is being unloaded needs it now.
    router.history.flush()
  }, [router])

  useEffect(() => {
    // A reload blurs nothing. Not `pagehide`: Chromium drops a history write made that late in a reload.
    window.addEventListener('beforeunload', flush)
    return () => {
      window.removeEventListener('beforeunload', flush)
      clearTimeout(pending.current?.timer)
    }
  }, [flush])

  function change(text: string) {
    setEntry({ index, text })
    clearTimeout(pending.current?.timer)
    const { pathname } = router.history.location
    const write = () => {
      // Never write into another entry than the one typed in (Back pressed while the write waited).
      // Same page, so nothing to guard: going through the unsaved-input blocker would make the write late for a reload.
      if (router.history.location.pathname !== pathname || router.history.location.state.__TSR_index !== index) return
      const changed = text.trim() !== (router.history.location.state.search ?? '').trim()
      void router.navigate({
        to: '.',
        search: changed ? (current) => ({ ...current, page: undefined }) : true,
        state: (state) => ({ ...state, search: text }),
        replace: true,
        resetScroll: false,
        ignoreBlocker: true,
      })
    }
    pending.current = { write, timer: window.setTimeout(flush, writeDelay) }
  }

  return { text: entry.text, committed: stored, inputProps: { value: entry.text, onChange: (event: { target: { value: string } }) => change(event.target.value), onBlur: flush } }
}
