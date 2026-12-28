import { createFileRoute } from '@tanstack/react-router'
import type { EmailOutboxStatus } from '@/features/hr/email-outbox/email-outbox-api'
import { EmailOutboxPage } from '@/features/hr/email-outbox/email-outbox-page'
import { pageParam } from '@/lib/page-param'

type OutboxSearch = { status?: EmailOutboxStatus; page?: number }

const statuses: readonly EmailOutboxStatus[] = ['Pending', 'Sent', 'Failed', 'Cancelled']

export const Route = createFileRoute('/app/email-outbox')({
  staticData: { access: 'emails.read' },
  // Anything unrecognised falls back to "All, page 1" instead of an error page.
  validateSearch: (search: Record<string, unknown>): OutboxSearch => ({
    status: statuses.includes(search.status as EmailOutboxStatus) ? (search.status as EmailOutboxStatus) : undefined,
    page: pageParam(search.page),
  }),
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
