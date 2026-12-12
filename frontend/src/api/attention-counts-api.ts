import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { api } from '@/api/client'
import { DashboardApiError } from '@/api/dashboard-api-error'
import { dashboardQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type AttentionCounts = components['schemas']['AttentionCountsResponse']

async function getAttentionCounts(): Promise<AttentionCounts> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/attention-counts')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}

/**
 * The sidebar badge counts. The path is part of the key, so every navigation refetches them (the previous numbers stay
 * on screen meanwhile); a failed request gives `undefined`, and the sidebar shows no badge.
 */
export function useAttentionCounts(pathname: string): AttentionCounts | undefined {
  const query = useQuery({
    queryKey: [...dashboardQueryKey, 'attention-counts', pathname],
    queryFn: getAttentionCounts,
    placeholderData: keepPreviousData,
  })
  return query.isError ? undefined : query.data
}
