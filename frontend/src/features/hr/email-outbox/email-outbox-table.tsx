import { Link } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { EmailOutboxItem } from './email-outbox-api'
import { StatusBadge } from '@/features/hr/shared/status-badge'

/** AC-16.12: a job is for an employee or for a candidate; the name links to that person's page. */
function RecipientLink({ item }: Readonly<{ item: EmailOutboxItem }>) {
  if (item.employeeId) {
    return (
      <>
        <Link to="/employees/$employeeId" params={{ employeeId: item.employeeId }} className="font-medium text-foreground hover:text-accent">
          {item.recipientName}
        </Link>
        <span className="ml-2 text-xs text-muted-foreground">Employee</span>
      </>
    )
  }
  if (item.candidateId) {
    return (
      <>
        <Link to="/candidates/$candidateId" params={{ candidateId: item.candidateId }} className="font-medium text-foreground hover:text-accent">
          {item.recipientName}
        </Link>
        <span className="ml-2 text-xs text-muted-foreground">Candidate</span>
      </>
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
          <TableHead>Last error</TableHead>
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
            <TableCell>{item.kind}</TableCell>
            <TableCell>
              <RecipientLink item={item} />
            </TableCell>
            <TableCell>
              <StatusBadge kind="email" status={item.status} />
            </TableCell>
            <TableCell>{item.attempts}</TableCell>
            <TableCell className="max-w-xs break-words whitespace-normal">{item.lastError ? item.lastError : <EmptyCell />}</TableCell>
            <TableCell>{formatDateTime(item.createdAt)}</TableCell>
            {/* The next attempt only means something while the job is waiting. */}
            <TableCell>{item.status === 'Pending' ? formatDateTime(item.nextAttemptAt) : <EmptyCell />}</TableCell>
            <TableCell>{item.sentAt ? formatDateTime(item.sentAt) : <EmptyCell />}</TableCell>
            <TableCell className="text-right">
              {item.status === 'Failed' && (
                <Button
                  variant="ghost"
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
