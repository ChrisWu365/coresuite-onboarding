import { useCan } from '@/components/layout/use-can'

/**
 * AC-31.20 / AC-31.23: the three permissions that guard a person's details. A candidate's submission link and the approval open all of them,
 * so a caller needs every one of them for those. `personal`, `health` and `pay` are each one of the groups the server withholds.
 */
export function useDetailAccess() {
  const personal = useCan('sensitive_data.read')
  const health = useCan('health.read')
  const pay = useCan('pay.read')
  return { personal, health, pay, all: personal && health && pay }
}
