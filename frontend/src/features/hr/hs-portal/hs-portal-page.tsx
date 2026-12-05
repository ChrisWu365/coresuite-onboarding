import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { PortalCard, PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { getHsPortal, hsPortalKey, HsPortalApiError, type HsPortal, type HsPortalBlock } from './hs-portal-api'
import { HsPortalItemCard } from './hs-portal-item'

const blockMessages: Record<HsPortalBlock, { title: string; text: string }> = {
  invalid: { title: 'This link is not valid', text: 'Check that you copied the whole link, or ask HR to send it again.' },
  expired: { title: 'This link has expired, ask HR for a new one', text: 'Nothing has been changed.' },
  locked: { title: 'This link is no longer active', text: 'There is nothing more to do here.' },
}

/** The anonymous H&S page of an employee: their documents and the acknowledge action. */
export function HsPortalPage({ token }: Readonly<{ token: string }>) {
  // A 403 / 404 on download or acknowledge replaces the page without another GET.
  const [blocked, setBlocked] = useState<HsPortalBlock>()
  const query = useQuery({ queryKey: hsPortalKey(token), queryFn: () => getHsPortal(token), refetchOnWindowFocus: false })

  const block = blocked ?? (query.error instanceof HsPortalApiError ? query.error.block : undefined)
  let content
  if (block) {
    const { title, text } = blockMessages[block]
    content = (
      <PortalCard title={title}>
        <p className="text-sm text-slate-600">{text}</p>
      </PortalCard>
    )
  } else if (query.data) {
    content = <HsPortalContent portal={query.data} token={token} onBlocked={setBlocked} refetch={() => void query.refetch()} />
  } else if (query.isError) {
    content = (
      <PortalFailed
        onRetry={() => void query.refetch()}
        message={query.error instanceof HsPortalApiError && query.error.status === 429 ? tooManyAttemptsMessage : 'We could not load your documents. Please try again.'}
      />
    )
  } else {
    content = <PortalLoading />
  }

  return <main className="mx-auto flex max-w-2xl flex-col gap-6 p-6">{content}</main>
}

type ContentProps = Readonly<{ portal: HsPortal; token: string; onBlocked: (block: HsPortalBlock) => void; refetch: () => void }>

function HsPortalContent({ portal, token, onBlocked, refetch }: ContentProps) {
  const queryClient = useQueryClient()
  // An item that vanished (superseded) is explained once the refreshed list arrives.
  const [refreshed, setRefreshed] = useState(false)
  return (
    <>
      <section className="flex flex-col gap-2 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
        <h1 className="text-xl font-semibold">Hello {portal.firstName}</h1>
        <p className="text-sm text-slate-600">Please read each document and acknowledge it.</p>
        <p className="text-xs text-slate-500">This link expires {formatDateTime(portal.expiresAt)}.</p>
      </section>
      {refreshed && (
        <p role="status" className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-sm text-amber-800">
          This document has been updated. The list has been refreshed.
        </p>
      )}
      {portal.items.length === 0 ? (
        <p className="text-sm text-slate-600">You have no H&amp;S documents to acknowledge.</p>
      ) : (
        <ul className="flex flex-col gap-4">
          {portal.items.map((item) => (
            <HsPortalItemCard
              key={item.id}
              token={token}
              item={item}
              onBlocked={onBlocked}
              onSuperseded={() => {
                setRefreshed(true)
                refetch()
              }}
              onAcknowledged={(updated) =>
                queryClient.setQueryData<HsPortal>(hsPortalKey(token), (old) =>
                  old && { ...old, items: old.items.map((existing) => (existing.id === updated.id ? updated : existing)) },
                )
              }
            />
          ))}
        </ul>
      )}
    </>
  )
}
