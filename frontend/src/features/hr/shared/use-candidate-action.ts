import { useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { candidatesQueryKey, dashboardQueryKey, sensitiveViewsQueryKey } from '@/api/query-keys'

/** Refreshes what a candidate (or, with `queryKey`, employee) action can have changed. */
export function useRefreshAfterAction(queryKey: readonly unknown[] = candidatesQueryKey) {
  const queryClient = useQueryClient()
  return (alsoRefresh: readonly QueryKey[] = []) => {
    for (const key of [queryKey, dashboardQueryKey, sensitiveViewsQueryKey, ...alsoRefresh]) void queryClient.invalidateQueries({ queryKey: key })
  }
}

/**
 * Runs one mutation with a shared pending flag and error message (also used for employee uploads via
 * `queryKey`). Success and failure both refresh the queries: after a 409 the page must show the state the server actually has.
 * Resolves to the result, or undefined when the call failed.
 */
export function useCandidateAction(queryKey: readonly unknown[] = candidatesQueryKey) {
  const refresh = useRefreshAfterAction(queryKey)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()

  async function run<T>(action: () => Promise<T>, alsoRefresh: readonly QueryKey[] = []): Promise<T | undefined> {
    setPending(true)
    setError(undefined)
    try {
      return await action()
    } catch (caught) {
      setError(errorMessage(caught))
      return undefined
    } finally {
      setPending(false)
      refresh(alsoRefresh)
    }
  }

  return { run, pending, error, clearError: () => setError(undefined) }
}
