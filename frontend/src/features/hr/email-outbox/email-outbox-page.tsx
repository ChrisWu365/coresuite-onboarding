import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useLocation } from '@tanstack/react-router'
import { Mail, RotateCw } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { useAttentionCounts } from '@/api/attention-counts-api'
import { dashboardQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { StatusTabs } from '@/components/ui/status-tabs'
import { emailOutboxKey, emailOutboxPrefix, listEmailOutbox, retryEmail, type EmailOutboxStatus } from './email-outbox-api'
import { EmailOutboxTable } from './email-outbox-table'
import { RetryAllFailedDialog } from './retry-all-failed-dialog'
import { Loading } from '@/components/ui/loading'

const statuses = ['Pending', 'Sent', 'Failed', 'Cancelled'] as const satisfies readonly EmailOutboxStatus[]

type Props = Readonly<{
  status: EmailOutboxStatus | undefined
  page: number
  onChange: (next: { status: EmailOutboxStatus | undefined; page: number }) => void
}>

export function EmailOutboxPage({ status, page, onChange }: Props) {
  const queryClient = useQueryClient()
  // The same query (and cache entry) as the sidebar badge: the shell asks for it under this path on every navigation.
  const pathname = useLocation({ select: (location) => location.pathname })
  const failedEmails = Number(useAttentionCounts(pathname)?.failedEmails) || 0
  const [retryingAll, setRetryingAll] = useState(false)
  const canManage = useCan('emails.manage')
  const [retryError, setRetryError] = useState<string>()
  const outbox = useQuery({
    queryKey: emailOutboxKey(status, page),
    queryFn: () => listEmailOutbox(status, page),
  })
  // The sidebar's failed-email count lives under the dashboard key.
  const refresh = () => Promise.all([queryClient.invalidateQueries({ queryKey: emailOutboxPrefix }), queryClient.invalidateQueries({ queryKey: dashboardQueryKey })])

  const retry = useMutation({
    mutationFn: retryEmail,
    onMutate: () => setRetryError(undefined),
    onSuccess: refresh,
    onError: (failure) => {
      setRetryError(errorMessage(failure))
      // A 409 / 404 means the job changed under us.
      if (failure instanceof ApiFieldError && (failure.status === 409 || failure.status === 404)) void refresh()
    },
  })

  // A retry error belongs to the view it happened in: clear it when the filter or page changes.
  const change: Props['onChange'] = (next) => {
    retry.reset()
    setRetryError(undefined)
    onChange(next)
  }

  const tabs = ['All', ...statuses].map((key) => ({
    key,
    label: key,
    ...(key === 'Failed' && failedEmails > 0 ? { count: failedEmails, tone: 'danger' as const } : {}),
  }))
  const data = outbox.data
  const pageSize = Number(data?.pageSize)
  const total = Number(data?.totalCount)
  const from = (page - 1) * pageSize + 1
  const to = Math.min(page * pageSize, total)

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Email outbox"
        actions={
          canManage && (
            <Button variant="secondary" onClick={() => setRetryingAll(true)}>
              <RotateCw className="size-4" />
              Retry all failed
            </Button>
          )
        }
      />

      {failedEmails > 0 && (
        <Alert tone="danger" title={`${failedEmails} ${failedEmails === 1 ? 'email' : 'emails'} failed to send`}>
          {canManage ? 'Retry them one by one, or all at once from the header.' : 'Ask a colleague who can manage emails to retry them.'}
        </Alert>
      )}

      {retryError && (
        <p role="alert" className="text-sm text-danger">
          {retryError}
        </p>
      )}

      <Card>
        <div className="border-b border-border px-3">
          <StatusTabs
            tabs={tabs}
            value={status ?? 'All'}
            onChange={(key) => change({ status: statuses.find((s) => s === key), page: 1 })}
          />
        </div>
        {outbox.isPending && <Loading>Loading the email outbox…</Loading>}
        {outbox.isError && <LoadError message="Could not load the email outbox." onRetry={() => void outbox.refetch()} />}
        {data && data.items.length === 0 && (
          <EmptyState
            icon={Mail}
            title="No emails in the outbox."
            action={
              total > 0 && (
                <Button variant="secondary" onClick={() => change({ status, page: 1 })}>
                  Back to the first page
                </Button>
              )
            }
          />
        )}
        {data && data.items.length > 0 && (
          <>
            <EmailOutboxTable
              items={data.items}
              retryingId={retry.isPending ? retry.variables : undefined}
              onRetry={canManage ? (id) => retry.mutate(id) : undefined}
            />
            <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-5 py-3 text-[13px] text-body">
              <span className="tabular-nums">
                Showing {from}–{to} of {total}
              </span>
              <div className="flex gap-2">
                <Button variant="secondary" size="sm" disabled={page <= 1} onClick={() => change({ status, page: page - 1 })}>
                  Previous
                </Button>
                <Button variant="secondary" size="sm" disabled={to >= total} onClick={() => change({ status, page: page + 1 })}>
                  Next
                </Button>
              </div>
            </div>
          </>
        )}
      </Card>

      {retryingAll && <RetryAllFailedDialog onClose={() => setRetryingAll(false)} />}
    </div>
  )
}
