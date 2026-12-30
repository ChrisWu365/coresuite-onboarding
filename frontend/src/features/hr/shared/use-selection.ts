import { useQueryClient, type QueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, useState } from 'react'
import { meQueryOptions } from '@/api/me-api'
import { useTenants } from '@/components/layout/tenant-context'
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

// Each list has its own entry, not under the key of its data: an invalidation must not touch what HR has ticked.
export const employeeSelectionKey = ['employee-selection'] as const
export const candidateSelectionKey = ['candidate-selection'] as const
const nobody: readonly string[] = []

/** The ticked people and the access version they were ticked under. */
type Stored = Readonly<{ version: string | undefined; ids: readonly string[] }>

/** What is stored under this version; ids from another one are never used. */
function storedIds(client: QueryClient, key: readonly string[], version: string | undefined) {
  const stored = client.getQueryData<Stored>(key)
  return stored?.version === version ? (stored?.ids ?? nobody) : nobody
}

/** The access version `me` holds now, which a callback made before a change does not know. */
const versionNow = (client: QueryClient, tenantId: string | undefined) =>
  client.getQueryData(meQueryOptions.queryKey)?.tenants.find((t) => t.id === tenantId)?.accessVersion

/**
 * The selected people of a list, kept in the query cache so that they survive opening one of them and coming back (AC-53.3,
 * AC-62.3). It ends with a page load, which is also how the company changes. What is shown is React state: the cache tells its
 * observers a moment later, and a controlled checkbox would spring back in between.
 *
 * AC-55.25: it also ends when the member's access changes. The stored entry names the version it belongs to,
 * the mounted list follows the version, and ids added by a callback from before the change (a late "select all") are ignored.
 */
export function useSelection(key: readonly string[] = employeeSelectionKey) {
  const client = useQueryClient()
  const company = useTenants()?.active
  const tenantId = company?.id
  const version = company?.accessVersion
  const [shown, setShown] = useState<Stored>(() => ({ version, ids: storedIds(client, key, version) }))
  if (shown.version !== version) setShown({ version, ids: nobody })
  const change = useCallback(
    (next: (current: readonly string[]) => readonly string[]) => {
      if (versionNow(client, tenantId) !== version) return
      // Without an observer the cache would drop the entry after five minutes.
      client.setQueryDefaults(key, { gcTime: Infinity, staleTime: Infinity })
      const value: Stored = { version, ids: next(storedIds(client, key, version)) }
      client.setQueryData(key, value)
      setShown(value)
    },
    [client, key, tenantId, version],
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
  return { ids: shown.ids, ...actions }
}
