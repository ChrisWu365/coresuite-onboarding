import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'

type Props<T> = Readonly<{
  title: string
  query: UseQueryResult<T>
  isEmpty: (data: T) => boolean
  emptyMessage: string
  children: (data: T) => ReactNode
}>

/** A dashboard card with its own loading, error (Retry refetches only this panel) and empty state. */
export function DashboardPanel<T>({ title, query, isEmpty, emptyMessage, children }: Props<T>) {
  const empty = query.isSuccess && isEmpty(query.data)
  return (
    <Card aria-label={title}>
      <CardHeader title={title} />
      {query.isSuccess && empty && <EmptyState title={emptyMessage} />}
      {!empty && (
        <CardContent>
          {query.isPending && <Loading compact />}
          {query.isError && (
            <LoadError variant="inline" message={`Could not load ${title.toLowerCase()}.`} onRetry={() => void query.refetch()} />
          )}
          {query.isSuccess && children(query.data)}
        </CardContent>
      )}
    </Card>
  )
}
