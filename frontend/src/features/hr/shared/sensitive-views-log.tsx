import { useInfiniteQuery } from '@tanstack/react-query'
import { sensitiveViewsKey } from '@/api/query-keys'
import { getSensitiveViews, type SensitiveViewEntry, type SensitiveViewSubject } from '@/api/sensitive-views-api'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { Chip } from '@/components/ui/chip'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDateTime } from './format-date-time'

const purposeText = { Approve: 'Approve', EditProfile: 'Edit profile', EditRightToWork: 'Edit right to work' } as const

const groupsOf = (e: SensitiveViewEntry) => [e.personal && 'Personal', e.health && 'Health', e.pay && 'Pay'].filter(Boolean).join(', ')

function Row({ entry: e }: Readonly<{ entry: SensitiveViewEntry }>) {
  return (
    <TableRow>
      <TableHead scope="row" className="h-auto bg-transparent py-2.5 text-sm font-medium text-foreground">
        {e.viewerEmail}
      </TableHead>
      <TableCell className="whitespace-normal">
        <span className="flex flex-wrap items-center gap-1.5">
          {e.item}
          {e.purpose && <span className="text-muted-foreground">· {purposeText[e.purpose]}</span>}
          {e.asCandidate && <Chip>as candidate</Chip>}
        </span>
        <span className="block text-xs text-muted-foreground">{groupsOf(e)}</span>
      </TableCell>
      <TableCell>{formatDateTime(e.viewedAt)}</TableCell>
    </TableRow>
  )
}

/**
 * AC-41.15 to AC-41.17: "Who viewed sensitive details" on a candidate's or employee's page, for members holding `sensitive_views.read`
 * (the server answers 403 to everyone else). Newest first, 20 at a time; the page after a Show or a download refetches it.
 */
export function SensitiveViewsLog({ subject, id }: Readonly<{ subject: SensitiveViewSubject; id: string }>) {
  const allowed = useCan('sensitive_views.read')
  const log = useInfiniteQuery({
    queryKey: sensitiveViewsKey(subject, id),
    queryFn: ({ pageParam }) => getSensitiveViews(subject, id, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => (last.hasMore ? last.items.at(-1)?.id : undefined),
    enabled: allowed,
  })
  if (!allowed) return null
  const entries = log.data?.pages.flatMap((page) => page.items) ?? []

  return (
    <Card aria-label="Who viewed sensitive details">
      <CardHeader title="Who viewed sensitive details" actions={<span className="text-[13px] font-normal text-muted-foreground">Visible to owners only</span>} />
      {log.isPending && <Loading>Loading…</Loading>}
      {log.isError && !log.data && <div className="p-5"><LoadError variant="inline" message="The list could not be loaded." onRetry={() => void log.refetch()} /></div>}
      {log.data && entries.length === 0 && <EmptyState title="No views yet" description="Nobody has viewed these details since this log began." />}
      {entries.length > 0 && (
        <Table className="min-w-[520px]">
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead scope="col">Who</TableHead>
              <TableHead scope="col">What was shown</TableHead>
              <TableHead scope="col">When</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {entries.map((entry) => (
              <Row key={entry.id} entry={entry} />
            ))}
          </TableBody>
        </Table>
      )}
      {log.isError && log.data && <div className="border-t border-border p-4"><LoadError variant="inline" message="The list could not be loaded." onRetry={() => void log.refetch()} /></div>}
      {log.hasNextPage && (
        <div className="border-t border-border px-5 py-3">
          <Button type="button" variant="secondary" size="sm" disabled={log.isFetchingNextPage} onClick={() => void log.fetchNextPage()}>
            {log.isFetchingNextPage ? 'Loading…' : 'Show more'}
          </Button>
        </div>
      )}
    </Card>
  )
}
