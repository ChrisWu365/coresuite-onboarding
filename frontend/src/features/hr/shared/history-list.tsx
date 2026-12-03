import type { components } from '@/api/schema'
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
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">History</h2>
      {history.length === 0 ? (
        <p className="text-sm text-slate-600">No history yet.</p>
      ) : (
        <ol aria-label="History" className="flex flex-col gap-3">
          {history.map((entry, index) => (
            <li key={`${index}-${entry.occurredAt}-${entry.action}`} className="flex flex-col gap-0.5 text-sm">
              <span className="font-medium">{actionLabel(entry.action)}</span>
              {detail(entry) && <span className="text-slate-600">{detail(entry)}</span>}
              <span className="text-xs text-slate-500">{formatDateTime(entry.occurredAt)}</span>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}
