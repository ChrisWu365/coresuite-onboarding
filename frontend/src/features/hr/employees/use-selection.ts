import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, useState } from 'react'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'

/** Adds ids in the order given, each once, until 500 people are selected (AC-53.6). */
export function addIds(selected: readonly string[], ids: readonly string[]): string[] {
  const all = new Set(selected)
  for (const id of ids) {
    if (all.size >= MAX_PEOPLE) break
    all.add(id)
  }
  return [...all]
}

// Not under `employeesQueryKey`: an invalidation of the employees must not touch what HR has ticked.
const selectionKey = ['employee-selection'] as const
const nobody: readonly string[] = []

/**
 * The selected employees, kept in the query cache so that they survive opening an employee and coming back (AC-53.3). It ends
 * with a page load, which is also how the company changes. What is shown is React state: the cache tells its observers a moment
 * later, and a controlled checkbox would spring back in between.
 */
export function useSelection() {
  const client = useQueryClient()
  const [ids, setIds] = useState(() => client.getQueryData<readonly string[]>(selectionKey) ?? nobody)
  const change = useCallback(
    (next: (current: readonly string[]) => readonly string[]) => {
      // Without an observer the cache would drop the entry after five minutes.
      client.setQueryDefaults(selectionKey, { gcTime: Infinity, staleTime: Infinity })
      const value = next(client.getQueryData<readonly string[]>(selectionKey) ?? nobody)
      client.setQueryData(selectionKey, value)
      setIds(value)
    },
    [client],
  )
  const actions = useMemo(
    () => ({
      add: (added: readonly string[]) => change((current) => addIds(current, added)),
      remove: (removed: readonly string[]) => {
        const gone = new Set(removed)
        change((current) => current.filter((id) => !gone.has(id)))
      },
      clear: () => change(() => nobody),
    }),
    [change],
  )
  return { ids, ...actions }
}
