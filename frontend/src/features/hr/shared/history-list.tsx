import { useId, useState } from 'react'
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

// AC-22.9: a long history shows only its latest events until the admin asks for the rest.
const collapsedCount = 3

/** Oldest first, as the server returns it; collapsed it shows the latest three. Shared by the candidate and employee pages (same entry shape). */
export function HistoryList({ history, actionLabel, detail }: ListProps) {
  const [showAll, setShowAll] = useState(false)
  const listId = useId()
  const collapsible = history.length > collapsedCount
  const first = collapsible && !showAll ? history.length - collapsedCount : 0

  return (
    <Card>
      <CardHeader title="History" />
      {history.length === 0 ? (
        <EmptyState title="No history yet." />
      ) : (
        <CardContent className="flex flex-col gap-2 py-2">
          <ol id={listId} aria-label="History" className="flex flex-col">
            {history.slice(first).map((entry, index) => (
              <li key={`${first + index}-${entry.occurredAt}-${entry.action}`} className="flex flex-col gap-0.5 border-t border-divider py-2.5 text-sm first:border-t-0">
                <span className="font-medium text-foreground">{actionLabel(entry.action)}</span>
                {detail(entry) && <span className="text-body">{detail(entry)}</span>}
                <span className="text-[13px] text-muted-foreground">{formatDateTime(entry.occurredAt)}</span>
              </li>
            ))}
          </ol>
          {collapsible && (
            <button
              type="button"
              aria-expanded={showAll}
              aria-controls={listId}
              onClick={() => setShowAll(!showAll)}
              className="h-8 self-start rounded-control text-sm font-medium text-accent hover:underline"
            >
              {showAll ? 'Show fewer' : `Show all ${history.length} events`}
            </button>
          )}
        </CardContent>
      )}
    </Card>
  )
}
