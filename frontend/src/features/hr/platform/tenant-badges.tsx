import { formatDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import type { TenantListItem } from './platform-api'

type Company = Pick<TenantListItem, 'status' | 'hasAccess'>

/** AC-34.9: no access for a reason other than the suspension means the last day has passed; `hasAccess` decides, the rule is not recomputed here. */
export const isExpired = (company: Company) => !company.hasAccess && company.status !== 'Suspended' && company.status !== 'Leaving'

/** The status badge, and "Expired" beside it once the last day has passed. */
export function TenantBadges({ company }: Readonly<{ company: Company }>) {
  return (
    <span className="inline-flex flex-wrap gap-1.5">
      <StatusBadge kind="tenant" status={company.status} />
      {isExpired(company) && <StatusBadge kind="tenant" status="Expired" />}
    </span>
  )
}

/** The last day with access as a New Zealand calendar day (it has no time of day), or "No end date". */
export const lastDayText = (expiresOn: string | null) => (expiresOn ? formatDate(expiresOn) : 'No end date')
