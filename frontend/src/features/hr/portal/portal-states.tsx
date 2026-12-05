import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalCard } from '@/features/hr/shared/portal-states'
import type { PortalBlock } from './portal-api'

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

export function PortalConfirmation({ submittedAt }: Readonly<{ submittedAt: string }>) {
  return (
    <PortalCard title="Thank you, your details have been submitted">
      <p role="status" className="text-sm text-slate-600">
        Submitted {formatDateTime(submittedAt)}. HR will review them and be in touch if anything is needed.
      </p>
    </PortalCard>
  )
}
