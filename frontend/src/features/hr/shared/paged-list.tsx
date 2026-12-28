import type { UseQueryResult } from '@tanstack/react-query'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { Pager } from '@/components/ui/pager'

type PageOf<Item> = Readonly<{ items: Item[]; totalCount: number | string; page: number | string; pageSize: number | string }>

type Props<Item> = Readonly<{
  /** Plural, as in "Loading employees…". */
  noun: 'employees' | 'candidates'
  icon: LucideIcon
  /** Uses `placeholderData: keepPreviousData`, so the previous rows stay while the next ones load. */
  query: UseQueryResult<PageOf<Item>>
  /** The typed search text is not the one asked for yet. */
  typing: boolean
  onPageChange: (page: number) => void
  /** A search text is part of the request. */
  searching: boolean
  /** Set while a named filter is on. */
  onRemoveFilter: (() => void) | undefined
  /** What shows when nothing matches and there is no search and no named filter. */
  empty: ReactNode
  children: (items: Item[]) => ReactNode
}>

/** The body of a server-paged list: loading, failure, the rows with their pager, and why there are none. */
export function PagedList<Item>({ noun, icon, query, typing, onPageChange, searching, onRemoveFilter, empty, children }: Props<Item>) {
  const { data, isPlaceholderData: stale } = query
  if (query.isError) {
    return <LoadError message={`Could not load the ${noun}. Reload the page to try again.`} onRetry={() => void query.refetch()} />
  }
  // An earlier request without rows says nothing about the one that is loading.
  if (!data || (stale && data.items.length === 0)) return <Loading>Loading {noun}…</Loading>

  const total = Number(data.totalCount)
  if (data.items.length > 0) {
    return (
      <div aria-busy={stale} className={stale ? 'opacity-50' : undefined}>
        {children(data.items)}
        <Pager
          page={Number(data.page)}
          pageSize={Number(data.pageSize)}
          total={total}
          onPage={onPageChange}
          loading={stale}
          disabled={typing}
          hideSinglePage
        />
      </div>
    )
  }
  if (total > 0) {
    return (
      <EmptyState
        icon={icon}
        title="This page is empty."
        description={`The list has ${total} ${total === 1 ? noun.slice(0, -1) : noun}.`}
        action={
          <Button variant="secondary" size="sm" onClick={() => onPageChange(1)}>
            Back to the first page
          </Button>
        }
      />
    )
  }
  if (searching) {
    return <EmptyState icon={icon} title={`No ${noun} match your search.`} description="To find someone by email, enter the whole address." />
  }
  if (onRemoveFilter) {
    return (
      <EmptyState
        icon={icon}
        title="Nobody is on this list any more."
        action={
          <Button variant="secondary" onClick={onRemoveFilter}>
            Remove filter
          </Button>
        }
      />
    )
  }
  return empty
}
