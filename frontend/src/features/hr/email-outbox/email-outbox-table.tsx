import { Link } from '@tanstack/react-router'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { emailKindLabel } from './email-kind-labels'
import type { EmailOutboxItem } from './email-outbox-api'

const linkClass = 'font-medium text-foreground hover:text-accent'

/** AC-53.20: a job held back by the daily limit is due already; a time in the past would read as a fault. */
const nextAttemptText = (at: string) => (new Date(at).getTime() <= Date.now() ? 'Waiting to be sent' : formatDateTime(at))

/** AC-16.12: a job is for an employee or for a candidate; the name links to that person's page, with a chip for which. */
function RecipientLink({ item }: Readonly<{ item: EmailOutboxItem }>) {
  // The page behind the name is another area (AC-31.15): without its read permission the name is plain text.
  const canOpenEmployee = useCan('employees.read')
  const canOpenCandidate = useCan('candidates.read')
  if (item.employeeId) {
    return (
      <span className="flex flex-wrap items-center gap-1.5">
        {canOpenEmployee ? (
          <Link to="/app/employees/$employeeId" params={{ employeeId: item.employeeId }} className={linkClass}>
            {item.recipientName}
          </Link>
        ) : (
          <span className="font-medium text-foreground">{item.recipientName}</span>
        )}
        <Chip>Employee</Chip>
      </span>
    )
  }
  if (item.candidateId) {
    return (
      <span className="flex flex-wrap items-center gap-1.5">
        {canOpenCandidate ? (
          <Link to="/app/candidates/$candidateId" params={{ candidateId: item.candidateId }} className={linkClass}>
            {item.recipientName}
          </Link>
        ) : (
          <span className="font-medium text-foreground">{item.recipientName}</span>
        )}
        <Chip>Candidate</Chip>
      </span>
    )
  }
  return <>{item.recipientName}</>
}

type Props = Readonly<{
  items: EmailOutboxItem[]
  retryingId: string | undefined
  /** Undefined for a member without `emails.manage`: the actions column is not shown (AC-31.15). */
  onRetry: ((id: string) => void) | undefined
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
          {onRetry && (
            <TableHead>
              <span className="sr-only">Actions</span>
            </TableHead>
          )}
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
            <TableCell className="tabular-nums">{item.status === 'Pending' ? nextAttemptText(item.nextAttemptAt) : <EmptyCell />}</TableCell>
            <TableCell className="tabular-nums">{item.sentAt ? formatDateTime(item.sentAt) : <EmptyCell />}</TableCell>
            {onRetry && (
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
            )}
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
