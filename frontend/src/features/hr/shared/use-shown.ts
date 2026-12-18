import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useRef, useState } from 'react'
import { sensitiveViewsQueryKey } from '@/api/query-keys'

export type Shown<T> = Readonly<{
  status: 'hidden' | 'loading' | 'shown' | 'failed'
  /** Only while `status` is `shown`; hiding, leaving the page or reloading drops it. */
  values: T | undefined
  /** Show, Try again or Hide; ignored while loading. */
  toggle: () => void
  /** Asks the server again (Retry of a form that loads on open). */
  load: () => void
}>

/**
 * AC-41.2: the full values of one card come from the server on every Show and live in this component's state only, never in the
 * query cache, so Hide, leaving the page or a reload drops them and the next Show asks again. A success wrote a log entry,
 * so the "Who viewed" list is refreshed. With `onOpen` (a form that needs the value, AC-41.4) the first load starts on mount.
 */
export function useShown<T>(fetchValues: () => Promise<T>, { onOpen = false }: Readonly<{ onOpen?: boolean }> = {}): Shown<T> {
  const queryClient = useQueryClient()
  const [state, setState] = useState<{ status: Shown<T>['status']; values?: T }>({ status: 'hidden' })
  const mounted = useRef(false)
  const started = useRef(false)
  const latest = useRef(fetchValues)
  useEffect(() => {
    latest.current = fetchValues
  })

  const load = useCallback(async () => {
    setState({ status: 'loading' })
    try {
      const values = await latest.current()
      if (!mounted.current) return
      setState({ status: 'shown', values })
      void queryClient.invalidateQueries({ queryKey: sensitiveViewsQueryKey })
    } catch {
      if (mounted.current) setState({ status: 'failed' })
    }
  }, [queryClient])

  useEffect(() => {
    mounted.current = true
    if (onOpen && !started.current) {
      started.current = true
      void load()
    }
    return () => {
      mounted.current = false
    }
  }, [onOpen, load])

  return {
    status: state.status,
    values: state.status === 'shown' ? state.values : undefined,
    toggle: () => {
      if (state.status === 'loading') return
      if (state.status === 'shown') setState({ status: 'hidden' })
      else void load()
    },
    load: () => void load(),
  }
}
