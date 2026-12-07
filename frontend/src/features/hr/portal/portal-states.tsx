import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalCard } from '@/features/hr/shared/portal-states'
import type { PortalBlock } from './portal-api'
import { PortalExpired } from './portal-expired'

const blockMessages: Record<Exclude<PortalBlock, 'expired'>, { title: string; text: string }> = {
  invalid: { title: 'This link is not valid', text: 'Check that you copied the whole link, or ask HR to send it again.' },
  closed: { title: 'This application is closed', text: 'There is nothing more to do here. Please contact HR if you have a question.' },
  locked: { title: 'Your details have already been submitted', text: 'There is nothing more to do right now.' },
}

export function PortalBlocked({ token, block, onBlock }: Readonly<{ token: string; block: PortalBlock; onBlock: (block: PortalBlock) => void }>) {
  if (block === 'expired') return <PortalExpired token={token} onBlock={onBlock} />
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
