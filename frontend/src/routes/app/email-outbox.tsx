import { createFileRoute } from '@tanstack/react-router'
import type { EmailOutboxStatus } from '@/features/hr/email-outbox/email-outbox-api'
import { EmailOutboxPage } from '@/features/hr/email-outbox/email-outbox-page'

type OutboxSearch = { status?: EmailOutboxStatus; page?: number }

// The server's largest accepted page.
const MAX_PAGE = 1_000_000
const statuses: readonly EmailOutboxStatus[] = ['Pending', 'Sent', 'Failed', 'Cancelled']

export const Route = createFileRoute('/app/email-outbox')({
  staticData: { access: 'emails.read' },
  // Anything unrecognised falls back to "All, page 1" instead of an error page.
  validateSearch: (search: Record<string, unknown>): OutboxSearch => {
    const page = Number(search.page)
    return {
      status: statuses.includes(search.status as EmailOutboxStatus) ? (search.status as EmailOutboxStatus) : undefined,
      page: Number.isInteger(page) && page > 1 && page <= MAX_PAGE ? page : undefined,
    }
  },
  component: RouteComponent,
})

function RouteComponent() {
  const { status, page = 1 } = Route.useSearch()
  const navigate = Route.useNavigate()
  return (
    <EmailOutboxPage
      status={status}
      page={page}
      onChange={(next) =>
        void navigate({
          search: {
            status: next.status,
            page: next.page > 1 ? next.page : undefined,
          },
        })
      }
    />
  )
}
