import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { PortalState } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { PortalApiError, resendPortalLink, type PortalBlock } from './portal-api'

const sentMessage = 'A new link has been sent to the email address we have on file.'
const unavailableMessage = 'We could not send a new link. Please try again in a few minutes.'
/** The mail service refuses, so waiting does not help and only the company can solve it. */
const refusedMessage = 'We could not send a new link. Please contact the person who invited you.'
const dailyLimitMessage = 'We could not send a new link today. Please try again tomorrow.'
const messageByReason: Partial<Record<string, string>> = { email_failed: refusedMessage, email_daily_limit: dailyLimitMessage }

/**
 * AC-11.1 / AC-11.2: an expired link offers a new one by email. The page shows nothing about the candidate, and the
 * confirmation names no address (the link's holder may not be the mailbox owner). `onBlock` moves to the matching
 * state when the server says the link is gone (404), locked or closed meanwhile.
 */
export function PortalExpired({ token, onBlock }: Readonly<{ token: string; onBlock: (block: PortalBlock) => void }>) {
  const [pending, setPending] = useState(false)
  const [sent, setSent] = useState(false)
  const [problem, setProblem] = useState<string>()

  async function resend() {
    setPending(true)
    setProblem(undefined)
    try {
      await resendPortalLink(token)
      setSent(true)
    } catch (error) {
      if (error instanceof PortalApiError && error.block && error.block !== 'expired') onBlock(error.block)
      else if (error instanceof PortalApiError && error.status === 429) setProblem(tooManyAttemptsMessage)
      else if (error instanceof PortalApiError && error.status === 409) setProblem('The current link is still valid. Please use the link we sent you.')
      else setProblem((error instanceof PortalApiError && messageByReason[error.reason ?? '']) || unavailableMessage)
    } finally {
      setPending(false)
    }
  }

  return (
    <PortalState
      tone="warning"
      title="Link expired for your security"
      action={
        !sent && (
          <Button size="lg" className="w-full" disabled={pending} onClick={() => void resend()}>
            Send me a new link
          </Button>
        )
      }
    >
      <p className="text-sm text-body">For your security, this link is no longer valid. We can email you a new one.</p>
      {sent ? (
        <p role="status" className="text-sm text-body">
          {sentMessage}
        </p>
      ) : (
        problem && (
          <p role="alert" className="text-sm text-danger">
            {problem}
          </p>
        )
      )}
    </PortalState>
  )
}
