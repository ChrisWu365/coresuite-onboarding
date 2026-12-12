import type { components } from '@/api/schema'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { formatDateTime } from '@/features/hr/shared/format-date-time'

/** The candidate and the employee history share one entry shape. */
type HistoryEntry = components['schemas']['CandidateHistoryEntry']

type ListProps = Readonly<{
  history: HistoryEntry[]
  actionLabel: (action: string) => string
  detail: (entry: HistoryEntry) => string | null
}>

/** Oldest first, as the server returns it. Shared by the candidate and employee pages (same entry shape). */
export function HistoryList({ history, actionLabel, detail }: ListProps) {
  return (
    <Card>
      <CardHeader title="History" />
      {history.length === 0 ? (
        <EmptyState title="No history yet." />
      ) : (
        <CardContent>
          <ol aria-label="History" className="flex flex-col gap-3">
            {history.map((entry, index) => (
              <li key={`${index}-${entry.occurredAt}-${entry.action}`} className="flex flex-col gap-0.5 text-sm">
                <span className="font-medium text-foreground">{actionLabel(entry.action)}</span>
                {detail(entry) && <span className="text-body">{detail(entry)}</span>}
                <span className="text-xs text-muted-foreground">{formatDateTime(entry.occurredAt)}</span>
              </li>
            ))}
          </ol>
        </CardContent>
      )}
    </Card>
  )
}
