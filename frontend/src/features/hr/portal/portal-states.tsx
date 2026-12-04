import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { PortalBlock } from './portal-api'

export function PortalCard({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
      <h1 className="text-xl font-semibold">{title}</h1>
      {children}
    </section>
  )
}

const blockMessages: Record<PortalBlock, { title: string; text: string }> = {
  invalid: { title: 'This link is not valid', text: 'Check that you copied the whole link, or ask HR to send it again.' },
  expired: { title: 'This link has expired, ask HR for a new one', text: 'Your details have not been submitted.' },
  locked: { title: 'Your details have already been submitted', text: 'There is nothing more to do right now.' },
}

export function PortalBlocked({ block }: Readonly<{ block: PortalBlock }>) {
  const { title, text } = blockMessages[block]
  return (
    <PortalCard title={title}>
      <p className="text-sm text-slate-600">{text}</p>
    </PortalCard>
  )
}

export function PortalLoading() {
  return (
    <p role="status" className="text-sm text-slate-600">
      Loading…
    </p>
  )
}

export function PortalFailed({ onRetry, message }: Readonly<{ onRetry: () => void; message?: string }>) {
  return (
    <PortalCard title="Something went wrong">
      <p role="alert" className="text-sm text-slate-600">
        {message ?? 'We could not load your form. Please try again.'}
      </p>
      <div>
        <Button onClick={onRetry}>Try again</Button>
      </div>
    </PortalCard>
  )
}

export function PortalConfirmation({ submittedAt }: Readonly<{ submittedAt: string }>) {
  return (
    <PortalCard title="Thank you, your details have been submitted">
      <p role="status" className="text-sm text-slate-600">
        Submitted {formatDateTime(submittedAt)}. HR will review them and be in touch if anything is needed.
      </p>
    </PortalCard>
  )
}
