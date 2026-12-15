import { formatDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'

/** An assignment stays active until its end date passes, so an active one may already carry a scheduled last day. */
export function AssignmentStatus({ isActive, endDate }: Readonly<{ isActive: boolean; endDate?: string | null }>) {
  return (
    <div className="flex flex-col items-start gap-1">
      <StatusBadge kind="assignment" status={isActive ? 'Active' : 'Ended'} />
      {isActive && endDate && <span className="text-xs text-muted-foreground">Ends {formatDate(endDate)}</span>}
    </div>
  )
}
