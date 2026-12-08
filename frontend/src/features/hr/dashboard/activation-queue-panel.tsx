import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { DashboardPanel } from './dashboard-panel'
import { activationQueueKey, getActivationQueue } from './dashboard-api'

/** AC-17.1: finished onboardings waiting for HR to activate them, oldest induction first (the server's order). */
export function ActivationQueuePanel() {
  const query = useQuery({ queryKey: activationQueueKey, queryFn: getActivationQueue })
  return (
    <DashboardPanel
      title="Ready for activation"
      query={query}
      isEmpty={(queue) => queue.items.length === 0}
      emptyMessage="No candidates are ready for activation."
    >
      {(queue) => (
        <>
          <p className="mb-2 text-2xl font-semibold" aria-label="Candidates ready for activation">
            {Number(queue.count)}
          </p>
          <ul className="flex flex-col gap-1 text-sm">
            {queue.items.map((item) => (
              <li key={item.id} className="flex items-baseline justify-between gap-3">
                <Link to="/candidates/$candidateId" params={{ candidateId: item.id }} className="text-indigo-600 hover:underline">
                  {item.fullName}
                </Link>
                {item.inductionSignedAt && <span className="text-slate-500">Signed {formatDateTime(item.inductionSignedAt)}</span>}
              </li>
            ))}
          </ul>
        </>
      )}
    </DashboardPanel>
  )
}
