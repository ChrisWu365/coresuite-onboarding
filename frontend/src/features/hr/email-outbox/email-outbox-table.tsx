import { Link } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { emailKindLabel } from './email-kind-labels'
import type { EmailOutboxItem } from './email-outbox-api'

const linkClass = 'font-medium text-foreground hover:text-accent'

/** AC-16.12: a job is for an employee or for a candidate; the name links to that person's page, with a chip for which. */
function RecipientLink({ item }: Readonly<{ item: EmailOutboxItem }>) {
  if (item.employeeId) {
    return (
      <span className="flex flex-wrap items-center gap-1.5">
        <Link to="/employees/$employeeId" params={{ employeeId: item.employeeId }} className={linkClass}>
          {item.recipientName}
        </Link>
        <Chip>Employee</Chip>
      </span>
    )
  }
  if (item.candidateId) {
    return (
      <span className="flex flex-wrap items-center gap-1.5">
        <Link to="/candidates/$candidateId" params={{ candidateId: item.candidateId }} className={linkClass}>
          {item.recipientName}
        </Link>
        <Chip>Candidate</Chip>
      </span>
    )
  }
  return <>{item.recipientName}</>
}

type Props = Readonly<{
  items: EmailOutboxItem[]
  retryingId: string | undefined
  onRetry: (id: string) => void
}>

export function EmailOutboxTable({ items, retryingId, onRetry }: Props) {
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Kind</TableHead>
          <TableHead>Recipient</TableHead>
          <TableHead>Status</TableHead>
          <TableHead>Attempts</TableHead>
          <TableHead>Created</TableHead>
          <TableHead>Next attempt</TableHead>
          <TableHead>Sent</TableHead>
          <TableHead>
            <span className="sr-only">Actions</span>
          </TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {items.map((item) => (
          <TableRow key={item.id}>
            <TableCell>{emailKindLabel(item.kind)}</TableCell>
            <TableCell>
              <RecipientLink item={item} />
            </TableCell>
            <TableCell className="whitespace-normal">
              <div className="flex flex-col items-start gap-1">
                <StatusBadge kind="email" status={item.status} />
                {item.lastError && <span className="max-w-xs text-xs break-words text-danger">{item.lastError}</span>}
              </div>
            </TableCell>
            <TableCell className="tabular-nums">{item.attempts}</TableCell>
            <TableCell className="tabular-nums">{formatDateTime(item.createdAt)}</TableCell>
            {/* The next attempt only means something while the job is waiting. */}
            <TableCell className="tabular-nums">{item.status === 'Pending' ? formatDateTime(item.nextAttemptAt) : <EmptyCell />}</TableCell>
            <TableCell className="tabular-nums">{item.sentAt ? formatDateTime(item.sentAt) : <EmptyCell />}</TableCell>
            <TableCell className="text-right">
              {item.status === 'Failed' && (
                <Button
                  variant="secondary"
                  size="sm"
                  aria-label={`Retry email for ${item.recipientName}`}
                  disabled={retryingId !== undefined}
                  onClick={() => onRetry(item.id)}
                >
                  {retryingId === item.id ? 'Retrying…' : 'Retry'}
                </Button>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
