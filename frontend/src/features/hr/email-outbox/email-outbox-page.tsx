import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Mail, RotateCw } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/features/hr/shared/load-error'
import { emailOutboxKey, emailOutboxPrefix, listEmailOutbox, retryEmail, type EmailOutboxStatus } from './email-outbox-api'
import { EmailOutboxTable } from './email-outbox-table'
import { RetryAllFailedDialog } from './retry-all-failed-dialog'

const messageClass = 'p-12 text-center text-sm text-slate-600'
const tabs: { label: string; status: EmailOutboxStatus | undefined }[] = [
  { label: 'All', status: undefined },
  { label: 'Pending', status: 'Pending' },
  { label: 'Sent', status: 'Sent' },
  { label: 'Failed', status: 'Failed' },
  { label: 'Cancelled', status: 'Cancelled' },
]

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
  const refresh = () => queryClient.invalidateQueries({ queryKey: emailOutboxPrefix })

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
      <HeaderAction>
        <Button onClick={() => setRetryingAll(true)}>
          <RotateCw className="size-4" />
          Retry all failed
        </Button>
      </HeaderAction>

      <h1 className="text-lg font-semibold">Email outbox</h1>

      <nav aria-label="Status filter" className="flex gap-2">
        {tabs.map((tab) => (
          <button
            key={tab.label}
            type="button"
            aria-pressed={tab.status === status}
            onClick={() => change({ status: tab.status, page: 1 })}
            className={`rounded-full border px-3 py-1 text-sm ${tab.status === status ? 'border-indigo-200 bg-indigo-50 text-indigo-600' : 'border-slate-200 text-slate-600'}`}
          >
            {tab.label}
          </button>
        ))}
      </nav>

      {retryError && (
        <p role="alert" className="text-sm text-rose-700">
          {retryError}
        </p>
      )}

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        {outbox.isPending && <p className={messageClass}>Loading the email outbox…</p>}
        {outbox.isError && <LoadError message="Could not load the email outbox." onRetry={() => void outbox.refetch()} />}
        {data && data.items.length === 0 && (
          <div className="flex flex-col items-center gap-3 p-12 text-center">
            <Mail className="size-5 text-slate-400" />
            <p className="text-sm font-medium">No emails in the outbox.</p>
            {total > 0 && (
              <Button variant="outline" onClick={() => change({ status, page: 1 })}>
                Back to the first page
              </Button>
            )}
          </div>
        )}
        {data && data.items.length > 0 && (
          <>
            <EmailOutboxTable
              items={data.items}
              retryingId={retry.isPending ? retry.variables : undefined}
              onRetry={(id) => retry.mutate(id)}
            />
            <div className="flex items-center justify-between border-t border-slate-200/80 px-4 py-2 text-sm text-slate-600">
              <span>
                Showing {from}–{to} of {total}
              </span>
              <div className="flex gap-2">
                <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => change({ status, page: page - 1 })}>
                  Previous
                </Button>
                <Button variant="outline" size="sm" disabled={to >= total} onClick={() => change({ status, page: page + 1 })}>
                  Next
                </Button>
              </div>
            </div>
          </>
        )}
      </section>

      {retryingAll && <RetryAllFailedDialog onClose={() => setRetryingAll(false)} />}
    </div>
  )
}
