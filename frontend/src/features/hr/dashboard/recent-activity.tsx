import { useQuery } from '@tanstack/react-query'
import { Activity } from 'lucide-react'
import { Avatar } from '@/components/ui/avatar'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { activityKey, getActivity } from './dashboard-api'
import { activitySentence } from './activity-sentences'
import { relativeTime } from './dashboard-format'

/** The latest five events, in plain sentences. Own query: a failing feed never blanks the rest of the page. */
export function RecentActivity() {
  const query = useQuery({ queryKey: activityKey, queryFn: getActivity })
  return (
    <Card aria-label="Recent activity">
      <CardHeader title="Recent activity" />
      {query.isPending && <div className="px-5 py-4"><Loading compact /></div>}
      {query.isError && (
        <div className="px-5 py-4">
          <LoadError variant="inline" message="Could not load recent activity." onRetry={() => void query.refetch()} />
        </div>
      )}
      {query.isSuccess && query.data.length === 0 && <EmptyState icon={Activity} title="No activity yet" />}
      {query.isSuccess && query.data.length > 0 && (
        <ol className="py-1">
          {/* The position is part of the key: one transition can write several rows with the same time, entity and action. */}
          {query.data.map((item, position) => {
            const { name, rest } = activitySentence(item)
            return (
              <li key={`${position}-${item.occurredAt}-${item.entityId}-${item.action}`} className="flex items-center gap-3 px-5 py-2">
                <Avatar name={name} />
                <span className="min-w-0 flex-1">
                  <span className="font-semibold text-foreground">{name}</span>
                  <span className="text-body">{rest}</span>
                </span>
                <time dateTime={item.occurredAt} className="text-[13px] text-muted-foreground tabular-nums">
                  {relativeTime(item.occurredAt)}
                </time>
              </li>
            )
          })}
        </ol>
      )}
    </Card>
  )
}
