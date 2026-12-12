import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { DashboardPanel } from './dashboard-panel'
import { getReviewQueue, reviewQueueKey } from './dashboard-api'

export function ReviewQueuePanel() {
  const query = useQuery({ queryKey: reviewQueueKey, queryFn: getReviewQueue })
  return (
    <DashboardPanel
      title="Review queue"
      query={query}
      isEmpty={(queue) => queue.items.length === 0}
      emptyMessage="No candidates awaiting review."
    >
      {(queue) => (
        <>
          <p className="mb-2 text-stat text-foreground" aria-label="Candidates awaiting review">
            {Number(queue.count)}
          </p>
          <ul className="flex flex-col gap-1 text-sm">
            {queue.items.map((item) => (
              <li key={item.id}>
                <Link to="/candidates/$candidateId" params={{ candidateId: item.id }} className="font-medium text-foreground hover:text-accent">
                  {item.fullName}
                </Link>
              </li>
            ))}
          </ul>
        </>
      )}
    </DashboardPanel>
  )
}
