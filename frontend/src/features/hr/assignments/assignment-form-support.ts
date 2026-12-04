import type { QueryClient } from '@tanstack/react-query'
import { employeesQueryKey, siteAssignmentsKey } from '@/api/query-keys'

/** Assigning or ending changes the employee pages and that site's assignment list. */
export function refreshAssignments(queryClient: QueryClient, siteId: string) {
  return Promise.all([
    queryClient.invalidateQueries({ queryKey: employeesQueryKey }),
    queryClient.invalidateQueries({ queryKey: siteAssignmentsKey(siteId) }),
  ])
}

export const selectClass = 'h-8 rounded-lg border border-input bg-transparent px-2 text-sm'
