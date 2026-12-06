import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { LoadError } from '@/features/hr/shared/load-error'

type Props<T> = Readonly<{
  title: string
  query: UseQueryResult<T>
  isEmpty: (data: T) => boolean
  emptyMessage: string
  children: (data: T) => ReactNode
}>

/** A dashboard card with its own loading, error (Retry refetches only this panel) and empty state. */
export function DashboardPanel<T>({ title, query, isEmpty, emptyMessage, children }: Props<T>) {
  return (
    <section aria-label={title} className="rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="mb-3 text-sm font-semibold">{title}</h2>
      {query.isPending && <p className="text-sm text-slate-600">Loading…</p>}
      {query.isError && (
        <LoadError variant="inline" message={`Could not load ${title.toLowerCase()}.`} onRetry={() => void query.refetch()} />
      )}
      {query.isSuccess && (isEmpty(query.data) ? <p className="text-sm text-slate-600">{emptyMessage}</p> : children(query.data))}
    </section>
  )
}
