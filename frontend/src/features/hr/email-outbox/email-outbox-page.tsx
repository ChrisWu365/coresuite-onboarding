import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Mail, RotateCw } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { dashboardQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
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
const tabs = ['All', ...statuses].map((key) => ({ key, label: key }))

type Props = Readonly<{
  status: EmailOutboxStatus | undefined
  page: number
  onChange: (next: { status: EmailOutboxStatus | undefined; page: number }) => void
}>

export function EmailOutboxPage({ status, page, onChange }: Props) {
  const queryClient = useQueryClient()
  const [retryingAll, setRetryingAll] = useState(false)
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
          <Button onClick={() => setRetryingAll(true)}>
            <RotateCw className="size-4" />
            Retry all failed
          </Button>
        }
      />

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
              onRetry={(id) => retry.mutate(id)}
            />
            <div className="flex items-center justify-between border-t border-border px-5 py-2.5 text-sm text-body">
              <span>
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
