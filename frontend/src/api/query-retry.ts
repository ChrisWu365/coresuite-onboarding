import { QueryClient } from '@tanstack/react-query'
import { ApiFieldError } from '@/api/api-field-error'

const maxRetries = 2

/**
 * Retries only what may fix itself, at most twice: a 5xx, or a network failure (fetch rejects with a
 * TypeError and there is no status). A 4xx and any other error (a bug, a thrown guard) never are.
 */
export function shouldRetryQuery(failureCount: number, error: unknown): boolean {
  if (failureCount >= maxRetries) return false
  if (error instanceof ApiFieldError) return error.status !== undefined && error.status >= 500
  return error instanceof TypeError
}

export const createQueryClient = () => new QueryClient({ defaultOptions: { queries: { retry: shouldRetryQuery } } })
