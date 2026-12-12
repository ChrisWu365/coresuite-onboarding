import { useQuery } from '@tanstack/react-query'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { DashboardPanel } from './dashboard-panel'
import { activityKey, getActivity } from './dashboard-api'

export function ActivityPanel() {
  const query = useQuery({ queryKey: activityKey, queryFn: getActivity })
  return (
    <DashboardPanel
      title="Recent activity"
      query={query}
      isEmpty={(items) => items.length === 0}
      emptyMessage="No recent activity."
    >
      {(items) => (
        <ul className="flex flex-col gap-2 text-sm">
          {/* The server returns newest first; the entity id is not shown, it is not a readable reference.
              The position is part of the key because one transition can write several rows with the same
              time, entity and action (offboarding completion ends each site assignment in one instant). */}
          {items.map((item, position) => (
            <li
              key={`${position}-${item.occurredAt}-${item.entityId}-${item.action}`}
              className="flex justify-between gap-3"
            >
              <span>
                <span className="font-medium text-foreground">{item.actor}</span> {item.action}
              </span>
              <time dateTime={item.occurredAt} className="shrink-0 text-muted-foreground">
                {formatDateTime(item.occurredAt)}
              </time>
            </li>
          ))}
        </ul>
      )}
    </DashboardPanel>
  )
}
