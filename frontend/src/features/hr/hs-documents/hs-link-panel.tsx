import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import { errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { emailHsLink, regenerateHsLink, type HsLink } from './hs-documents-api'

type CopyState = 'idle' | 'copied' | 'failed'

/** Admin actions for the employee's H&S link: copy a new one (after a confirmation) or queue it by email. */
export function HsLinkPanel({ employeeId }: Readonly<{ employeeId: string }>) {
  const [confirming, setConfirming] = useState(false)
  const [busy, setBusy] = useState(false)
  const [link, setLink] = useState<HsLink>()
  const [queued, setQueued] = useState(false)
  const [error, setError] = useState<string>()
  const [copyState, setCopyState] = useState<CopyState>('idle')

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError(undefined)
    try {
      await action()
    } catch (failure) {
      setError(errorMessage(failure))
    } finally {
      setBusy(false)
    }
  }

  const regenerate = () =>
    run(async () => {
      setLink(await regenerateHsLink(employeeId))
      setCopyState('idle')
      setQueued(false)
      setConfirming(false)
    })

  const sendEmail = () =>
    run(async () => {
      await emailHsLink(employeeId)
      // The queued email will issue a new link, so the one shown here is as good as replaced.
      setLink(undefined)
      setQueued(true)
    })

  const closeConfirm = () => {
    setConfirming(false)
    setError(undefined)
  }

  async function copy(url: string) {
    try {
      await navigator.clipboard.writeText(url)
      setCopyState('copied')
    } catch {
      setCopyState('failed')
    }
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="flex gap-2">
        <Button type="button" variant="outline" size="sm" disabled={busy} onClick={() => setConfirming(true)}>
          Copy new link
        </Button>
        <Button type="button" variant="outline" size="sm" disabled={busy} onClick={() => void sendEmail()}>
          Email link
        </Button>
      </div>
      {link && (
        <div className="flex flex-col gap-1.5">
          <div className="flex gap-2">
            <Input aria-label="H&S link" readOnly value={link.url} onFocus={(e) => e.target.select()} />
            <Button type="button" variant="outline" onClick={() => void copy(link.url)}>
              {copyState === 'copied' ? <Check className="size-4" /> : <Copy className="size-4" />}
              {copyState === 'copied' ? 'Copied' : 'Copy'}
            </Button>
          </div>
          {copyState === 'failed' && (
            <p role="alert" className="text-xs text-rose-700">
              Could not copy automatically. Select the link and copy it manually.
            </p>
          )}
          <p className="text-xs text-slate-600">Expires {formatDateTime(link.expiresAt)}. It cannot be shown again.</p>
        </div>
      )}
      {queued && (
        <p role="status" className="text-sm">
          Link email queued.{' '}
          <Link to="/email-outbox" className="text-indigo-600 underline">
            Open the Email outbox
          </Link>
        </p>
      )}
      {error && !confirming && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      {confirming && (
        <Dialog open onOpenChange={(open) => !open && !busy && closeConfirm()}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>Copy a new link</DialogTitle>
              <DialogDescription>
                The previous link, including any emailed one, stops working. A link email that is still waiting to be sent will replace this link when it is sent.
              </DialogDescription>
            </DialogHeader>
            {error && (
              <p role="alert" className="text-sm text-rose-700">
                {error}
              </p>
            )}
            <DialogFooter>
              <Button type="button" variant="outline" disabled={busy} onClick={closeConfirm}>
                Cancel
              </Button>
              <Button type="button" disabled={busy} onClick={() => void regenerate()}>
                {busy ? 'Creating…' : 'Create new link'}
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </div>
  )
}
