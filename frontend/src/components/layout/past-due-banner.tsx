import { Alert } from '@/components/ui/alert'
import { useTenants } from './tenant-context'

/** AC-29.13 / AC-37.11: a past-due company keeps working; every admin page says so to its owners only (AC-31.25), the people who can act on it. Not closable; it follows `me` at the next page load. */
export function PastDueBanner() {
  const tenants = useTenants()
  if (tenants?.active.status !== 'PastDue' || !tenants.active.isOwner) return null
  return (
    <Alert tone="warning" title="Payment for CoreSuite is overdue" className="mb-4">
      You can keep working as usual. To avoid losing access, please contact your CoreSuite provider.
    </Alert>
  )
}
