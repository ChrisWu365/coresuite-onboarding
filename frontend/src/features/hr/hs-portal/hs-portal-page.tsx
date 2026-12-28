import { usePageTitle } from '@/components/layout/use-page-title'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { usePortalCompany } from '@/components/layout/portal-company'
import { Alert } from '@/components/ui/alert'
import { PortalFailed, PortalLoading, PortalState } from '@/features/hr/shared/portal-states'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { getHsPortal, hsPortalKey, HsPortalApiError, type HsPortal, type HsPortalBlock } from './hs-portal-api'
import { HsPortalItemCard } from './hs-portal-item'

const blockMessages: Record<HsPortalBlock, { tone: 'danger' | 'warning' | 'neutral'; title: string; text: string }> = {
  invalid: { tone: 'danger', title: 'This link is not valid', text: 'Check that you copied the whole link, or ask HR to send it again.' },
  expired: { tone: 'warning', title: 'This link has expired, ask HR for a new one', text: 'Nothing has been changed.' },
  unavailable: { tone: 'neutral', title: 'This page is not available right now', text: 'Please contact your employer.' },
  locked: { tone: 'neutral', title: 'This link is no longer active', text: 'There is nothing more to do here.' },
}

/** The anonymous H&S page of an employee: their documents and the acknowledge action. */
export function HsPortalPage({ token }: Readonly<{ token: string }>) {
  usePageTitle('H&S documents')
  // A 403 / 404 on download or acknowledge replaces the page without another GET.
  const [blocked, setBlocked] = useState<HsPortalBlock>()
  const query = useQuery({ queryKey: hsPortalKey(token), queryFn: () => getHsPortal(token), refetchOnWindowFocus: false })

  const block = blocked ?? (query.error instanceof HsPortalApiError ? query.error.block : undefined)
  // AC-34.21: a refused link names no company anywhere.
  usePortalCompany(block ? undefined : query.data?.companyName)
  let content
  if (block) {
    const { tone, title, text } = blockMessages[block]
    content = (
      <PortalState tone={tone} title={title}>
        <p className="text-sm text-body">{text}</p>
      </PortalState>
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

  // The frame (header and column) comes from `routes/_portal/route.tsx`.
  return content
}

type ContentProps = Readonly<{ portal: HsPortal; token: string; onBlocked: (block: HsPortalBlock) => void; refetch: () => void }>

function HsPortalContent({ portal, token, onBlocked, refetch }: ContentProps) {
  const queryClient = useQueryClient()
  // An item that vanished (superseded) is explained once the refreshed list arrives.
  const [refreshed, setRefreshed] = useState(false)
  return (
    <>
      <div className="flex flex-col gap-1.5">
        <h1 className="text-title tracking-[-0.01em] text-foreground">Hello {portal.firstName}</h1>
        <p className="text-sm text-body">Please read each document and acknowledge it.</p>
        <p className="text-[13px] text-muted-foreground">This link expires {formatDateTime(portal.expiresAt)}.</p>
      </div>
      {refreshed && <Alert tone="warning" title="This document has been updated. The list has been refreshed." />}
      {portal.items.length === 0 ? (
        <p className="text-sm text-body">You have no H&amp;S documents to acknowledge.</p>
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
