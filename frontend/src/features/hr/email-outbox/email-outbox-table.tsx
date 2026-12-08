import { Link } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { EmailOutboxItem } from './email-outbox-api'
import { EmailOutboxStatusBadge } from './email-outbox-status-badge'

/** AC-16.12: a job is for an employee or for a candidate; the name links to that person's page. */
function RecipientLink({ item }: Readonly<{ item: EmailOutboxItem }>) {
  if (item.employeeId) {
    return (
      <>
        <Link to="/employees/$employeeId" params={{ employeeId: item.employeeId }} className="text-indigo-600">
          {item.recipientName}
        </Link>
        <span className="ml-2 text-xs text-slate-500">Employee</span>
      </>
    )
  }
  if (item.candidateId) {
    return (
      <>
        <Link to="/candidates/$candidateId" params={{ candidateId: item.candidateId }} className="text-indigo-600">
          {item.recipientName}
        </Link>
        <span className="ml-2 text-xs text-slate-500">Candidate</span>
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
    <table className="w-full text-sm">
      <thead>
        <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
          <th className="px-4 py-2">Kind</th>
          <th className="px-4 py-2">Recipient</th>
          <th className="px-4 py-2">Status</th>
          <th className="px-4 py-2">Attempts</th>
          <th className="px-4 py-2">Last error</th>
          <th className="px-4 py-2">Created</th>
          <th className="px-4 py-2">Next attempt</th>
          <th className="px-4 py-2">Sent</th>
          <th className="px-4 py-2">
            <span className="sr-only">Actions</span>
          </th>
        </tr>
      </thead>
      <tbody>
        {items.map((item) => (
          <tr key={item.id} className="border-b border-slate-100 last:border-0">
            <td className="px-4 py-2">{item.kind}</td>
            <td className="px-4 py-2">
              <RecipientLink item={item} />
            </td>
            <td className="px-4 py-2">
              <EmailOutboxStatusBadge status={item.status} />
            </td>
            <td className="px-4 py-2">{item.attempts}</td>
            <td className="px-4 py-2">{item.lastError ? item.lastError : <EmptyCell />}</td>
            <td className="px-4 py-2">{formatDateTime(item.createdAt)}</td>
            {/* The next attempt only means something while the job is waiting. */}
            <td className="px-4 py-2">{item.status === 'Pending' ? formatDateTime(item.nextAttemptAt) : <EmptyCell />}</td>
            <td className="px-4 py-2">{item.sentAt ? formatDateTime(item.sentAt) : <EmptyCell />}</td>
            <td className="px-4 py-2 text-right">
              {item.status === 'Failed' && (
                <Button
                  variant="outline"
                  size="sm"
                  aria-label={`Retry email for ${item.recipientName}`}
                  disabled={retryingId !== undefined}
                  onClick={() => onRetry(item.id)}
                >
                  {retryingId === item.id ? 'Retrying…' : 'Retry'}
                </Button>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
