import { useQuery } from '@tanstack/react-query'
import { meQueryOptions } from '@/api/me-api'

/** Whether the signed-in account holds the platform right (AC-45.9). The API stays the authority; this only decides what shows. */
export function usePlatformAdmin(): boolean {
  return useQuery(meQueryOptions).data?.isPlatformAdmin === true
}
