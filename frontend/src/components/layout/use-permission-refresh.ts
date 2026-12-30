import { useQuery, useQueryClient, type Query, type QueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { meQueryOptions, onAccessVersion, onPermissionDenied } from '@/api/me-api'

// An answer that disagrees with `me` is a matter of a moment at most; do not ask again for every one.
const calmMs = 5000

// The access version under which each query cache was filled. Not a ref: the gate can mount again over the same cache (AC-45.11).
const heldVersion = new WeakMap<QueryClient, string>()
const notMe = (query: Query) => query.queryKey[0] !== meQueryOptions.queryKey[0]

/**
 * Nothing read under the old access stays. Pages not open are forgotten. The open one is read again while it keeps showing what
 * it has, because a reset would unmount its forms and dialogs together with the typed input; only an answer that is refused or
 * cannot be read any more is then dropped, as soon as its own read has failed. A request still on its way was sent before the
 * change, so it is asked again too.
 */
async function dropOldAnswers(queryClient: QueryClient) {
  queryClient.removeQueries({ type: 'inactive', predicate: notMe })
  await queryClient.cancelQueries({ predicate: notMe })
  const readAgain = async (query: Query) => {
    const only = { queryKey: query.queryKey, exact: true }
    await queryClient.invalidateQueries(only)
    if (query.state.status === 'error') await queryClient.resetQueries(only)
  }
  await Promise.all(queryClient.getQueryCache().findAll({ predicate: notMe }).map(readAgain))
}

/** AC-55.25: when `me` names another access version (role, limit or sites), the stored answers go. */
function useDropOnAccessChange(tenantId: string | undefined) {
  const queryClient = useQueryClient()
  const version = useQuery(meQueryOptions).data?.tenants.find((t) => t.id === tenantId)?.accessVersion

  useEffect(() => {
    if (version === undefined) return
    const before = heldVersion.get(queryClient)
    heldVersion.set(queryClient, version)
    if (before !== undefined && before !== version) void dropOldAnswers(queryClient)
  }, [queryClient, version])
}

/**
 * Reads `me` when answers say it may be out of date: once however many say so at the same time, and at most once per calm
 * period. A version heard meanwhile is remembered and compared when the period ends. A value whose read left `me` as it was
 * is not asked about again, until `me` changes or another value is heard; a failed read is not such a case.
 */
function createMeReader(queryClient: QueryClient, tenantId: string | undefined) {
  let reading = false
  let calmUntil = 0
  let waiting: string | undefined
  let timer: ReturnType<typeof setTimeout> | undefined
  let fruitless: string | undefined
  let stopped = false

  const held = () => queryClient.getQueryData(meQueryOptions.queryKey)?.tenants.find((t) => t.id === tenantId)?.accessVersion
  const pair = (version: string) => `${held()} ${version}`
  const isNews = (version: string) => held() !== undefined && held() !== version && pair(version) !== fruitless
  const calm = () => reading || Date.now() < calmUntil

  const read = async (heard?: string) => {
    clearTimeout(timer)
    timer = undefined
    waiting = undefined
    reading = true
    try {
      await queryClient.refetchQueries({ queryKey: meQueryOptions.queryKey, exact: true }, { throwOnError: true })
      if (heard !== undefined && heard !== held()) fruitless = pair(heard)
    } catch {
      // The page keeps what it shows; a later answer asks again.
    } finally {
      calmUntil = Date.now() + calmMs
      reading = false
      compareLater()
    }
  }

  const compareLater = () => {
    if (stopped || reading || timer !== undefined || waiting === undefined) return
    timer = setTimeout(() => {
      timer = undefined
      if (waiting !== undefined && isNews(waiting)) void read(waiting)
    }, calmUntil - Date.now())
  }

  return {
    refused: () => {
      if (!calm()) void read()
    },
    heard: (version: string) => {
      // An answer that agrees ends the memory: the same other value later is a new change.
      if (version === held()) fruitless = undefined
      if (!isNews(version)) return
      if (!calm()) {
        void read(version)
        return
      }
      waiting = version
      compareLater()
    },
    stop: () => {
      stopped = true
      clearTimeout(timer)
    },
  }
}

/**
 * Asks `me` again when what it says may be out of date, and the menu, the buttons and the page guard follow. Nothing else on
 * the page is touched here.
 * - AC-31.21: an action was refused with `permission_denied`; it shows its own message.
 * - AC-55.18, AC-55.25: an answer names another access version than `me`. A limit causes no refusal on a list.
 */
export function usePermissionRefresh(tenantId: string | undefined) {
  useDropOnAccessChange(tenantId)
  const queryClient = useQueryClient()

  useEffect(() => {
    const reader = createMeReader(queryClient, tenantId)
    const stopRefused = onPermissionDenied(reader.refused)
    const stopVersion = onAccessVersion(reader.heard)
    return () => {
      reader.stop()
      stopRefused()
      stopVersion()
    }
  }, [queryClient, tenantId])
}
