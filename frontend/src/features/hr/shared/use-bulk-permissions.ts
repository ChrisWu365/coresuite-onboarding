import { useCan } from '@/components/layout/use-can'

/** AC-53.10: which bulk actions the member may start. `hs.manage` includes `hs.read` and `employees.read`. */
export function useBulkPermissions() {
  const assign = useCan('employees.manage', 'sites.read')
  const hs = useCan('hs.manage')
  return { site: assign, hs }
}
