import { useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiFieldError } from '@/api/api-field-error'
import { candidatesQueryKey } from './candidates-api'

/** First server message: `status` (409), then `reason`, then any other field. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiFieldError) {
    const { status, reason } = error.fieldErrors
    const message = status?.[0] ?? reason?.[0] ?? Object.values(error.fieldErrors).find((m) => m[0])?.[0]
    if (message) return message
  }
  return 'The action failed. Please try again.'
}

/**
 * Runs one mutation with a shared pending flag and error message (also used for employee uploads via
 * `queryKey`). Success and failure both refresh the queries: after a 409 the page must show the state the server actually has.
 * Resolves to the result, or undefined when the call failed.
 */
export function useCandidateAction(queryKey: readonly unknown[] = candidatesQueryKey) {
  const queryClient = useQueryClient()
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
      for (const key of [queryKey, ...alsoRefresh]) void queryClient.invalidateQueries({ queryKey: key })
    }
  }

  return { run, pending, error, clearError: () => setError(undefined) }
}
