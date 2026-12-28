import { useQuery } from '@tanstack/react-query'
import { siteAssignmentsKey } from '@/api/query-keys'
import { listSiteAssignments } from './assignments-api'

/** The assignments of one site. The site page's summary and its Assignments card read the same cache entry. */
export function useSiteAssignments(siteId: string, enabled = true) {
  return useQuery({ queryKey: siteAssignmentsKey(siteId), queryFn: () => listSiteAssignments(siteId), enabled })
}
