import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import type { CandidateLink } from './candidates-api'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{
  link: CandidateLink | undefined
  pending: boolean
  error: string | undefined
  onConfirm: (sendEmail: boolean) => void
  onClose: () => void
}>

/** Regenerates the submission link. The new link is shown once, inside this dialog; closing ends it. */
export function RegenerateLinkDialog({ link, pending, error, onConfirm, onClose }: Props) {
  const [sendEmail, setSendEmail] = useState(false)

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{link ? 'New submission link' : 'Regenerate link'}</DialogTitle>
          <DialogDescription>
            {link
              ? 'Give the candidate this link. The previous link no longer works.'
              : 'Issues a new link and invalidates the current one.'}
          </DialogDescription>
        </DialogHeader>
        {link ? (
          <>
            <SubmissionLinkPanel link={link} />
            <DialogFooter>
              <Button type="button" onClick={onClose}>
                Done
              </Button>
            </DialogFooter>
          </>
        ) : (
          <>
            <div className="flex items-center gap-2">
              <input
                id="regenerate-send-email"
                type="checkbox"
                className="size-4 accent-accent"
                checked={sendEmail}
                onChange={(event) => setSendEmail(event.target.checked)}
              />
              <Label htmlFor="regenerate-send-email">Send the link by email</Label>
            </div>
            {error && (
              <p role="alert" className="text-sm text-danger">
                {error}
              </p>
            )}
            {pending && (
              <p role="status" className="text-sm text-muted-foreground">
                Regenerating the link… sending the email can take a few seconds.
              </p>
            )}
            <DialogFooter>
              <Button type="button" variant="secondary" disabled={pending} onClick={onClose}>
                Cancel
              </Button>
              <Button type="button" disabled={pending} onClick={() => onConfirm(sendEmail)}>
                {pending ? 'Regenerating…' : 'Regenerate link'}
              </Button>
            </DialogFooter>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
