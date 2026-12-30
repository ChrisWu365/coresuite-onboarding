import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { ActionDialog } from '@/components/ui/action-dialog'
import { Input } from '@/components/ui/input'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { emailHsLink, regenerateHsLink, type HsLink } from './hs-documents-api'

type CopyState = 'idle' | 'copied' | 'failed'

const oldLinkWarning = 'The previous link stops working, also one that was sent by email.'

/** Admin actions for the employee's H&S link: copy a new one or queue it by email, each after a confirmation (AC-47.23). */
export function HsLinkPanel({ employeeId }: Readonly<{ employeeId: string }>) {
  const [confirming, setConfirming] = useState<'copy' | 'email'>()
  const [link, setLink] = useState<HsLink>()
  const [queued, setQueued] = useState(false)
  const [copyState, setCopyState] = useState<CopyState>('idle')
  // Only the buttons follow the role: a message the panel is showing stays on screen when the role changes (AC-31.21).
  const canManage = useCan('hs.manage')
  const canOpenLog = useCan('emails.read')
  // AC-55.11: a copied link outlives the limit, so a limited member only emails one.
  const limited = useSiteLimited()

  const regenerate = async () => {
    setLink(await regenerateHsLink(employeeId))
    setCopyState('idle')
    setQueued(false)
  }

  const sendEmail = async () => {
    await emailHsLink(employeeId)
    // The queued email will issue a new link, so the one shown here is as good as replaced.
    setLink(undefined)
    setQueued(true)
  }

  const close = () => setConfirming(undefined)

  async function copy(url: string) {
    try {
      await navigator.clipboard.writeText(url)
      setCopyState('copied')
    } catch {
      setCopyState('failed')
    }
  }

  // Without hs.manage there is nothing to offer: render nothing, so the card has no gap, unless a message is still to be shown.
  if (!canManage && !link && !queued && !confirming) return null

  return (
    <div className="flex flex-col gap-3">
      {canManage && (
        <div className="flex gap-2">
          {!limited && (
            <Button type="button" variant="secondary" size="sm" onClick={() => setConfirming('copy')}>
              Copy new link
            </Button>
          )}
          <Button type="button" variant="secondary" size="sm" onClick={() => setConfirming('email')}>
            Email link
          </Button>
        </div>
      )}
      {link && (
        <div className="flex flex-col gap-1.5">
          <div className="flex gap-2">
            <Input aria-label="H&S link" readOnly value={link.url} onFocus={(e) => e.target.select()} />
            <Button type="button" variant="secondary" onClick={() => void copy(link.url)}>
              {copyState === 'copied' ? <Check className="size-4" /> : <Copy className="size-4" />}
              {copyState === 'copied' ? 'Copied' : 'Copy'}
            </Button>
          </div>
          {copyState === 'failed' && (
            <p role="alert" className="text-xs text-danger">
              Could not copy automatically. Select the link and copy it manually.
            </p>
          )}
          <p className="text-xs text-muted-foreground">Expires {formatDateTime(link.expiresAt)}. It cannot be shown again.</p>
        </div>
      )}
      {queued && (
        <p role="status" className="text-sm text-body">
          Link email queued.{' '}
          {canOpenLog && (
            <Link to="/app/email-outbox" className="text-accent underline">
              Open the Email log
            </Link>
          )}
        </p>
      )}
      {confirming === 'copy' && (
        <ActionDialog
          title="Copy a new link"
          description={`${oldLinkWarning} A link email that is still waiting to be sent is cancelled.`}
          confirmLabel="Create new link"
          busyLabel="Creating…"
          action={regenerate}
          onClose={close}
          onDone={close}
        />
      )}
      {confirming === 'email' && (
        <ActionDialog
          title="Email a new link"
          description={`${oldLinkWarning} This happens when the email is sent. If a link email is already waiting, only that one is sent.`}
          confirmLabel="Email link"
          busyLabel="Queuing…"
          action={sendEmail}
          onClose={close}
          onDone={close}
        />
      )}
    </div>
  )
}
