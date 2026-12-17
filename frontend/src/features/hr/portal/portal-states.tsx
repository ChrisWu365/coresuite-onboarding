import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalState } from '@/features/hr/shared/portal-states'
import type { PortalBlock } from './portal-api'
import { PortalExpired } from './portal-expired'

const blockMessages: Record<Exclude<PortalBlock, 'expired'>, { tone: 'danger' | 'success' | 'neutral'; title: string; text: string }> = {
  invalid: { tone: 'danger', title: 'This link is not valid', text: 'Check that you copied the whole link, or ask HR to send it again.' },
  closed: { tone: 'neutral', title: 'This application is closed', text: 'There is nothing more to do here. Please contact HR if you have a question.' },
  // AC-29.26: the company has no access. Says nothing of why, and offers nothing to retry.
  unavailable: { tone: 'neutral', title: 'This page is not available right now', text: 'Please contact your employer.' },
  locked: { tone: 'success', title: 'Your details have already been submitted', text: 'There is nothing more to do right now.' },
}

export function PortalBlocked({ token, block, onBlock }: Readonly<{ token: string; block: PortalBlock; onBlock: (block: PortalBlock) => void }>) {
  if (block === 'expired') return <PortalExpired token={token} onBlock={onBlock} />
  const { tone, title, text } = blockMessages[block]
  return (
    <PortalState tone={tone} title={title}>
      <p className="text-sm text-body">{text}</p>
    </PortalState>
  )
}

export function PortalConfirmation({ submittedAt }: Readonly<{ submittedAt: string }>) {
  return (
    <PortalState tone="success" title="Thank you, your details have been submitted">
      <p role="status" className="text-sm text-body">
        Submitted {formatDateTime(submittedAt)}. HR will review them and be in touch if anything is needed.
      </p>
    </PortalState>
  )
}
