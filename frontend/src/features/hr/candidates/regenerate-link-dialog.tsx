import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import type { CandidateLink } from './candidates-api'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{
  link: CandidateLink | undefined
  pending: boolean
  error: string | undefined
  onConfirm: (sendEmail: boolean) => void
  onClose: () => void
}>

function description(link: CandidateLink | undefined, seesLink: boolean) {
  if (link?.submissionUrl === null) return 'The previous link no longer works.'
  if (link) return 'Give the candidate this link. The previous link no longer works.'
  if (seesLink) return 'Issues a new link and invalidates the current one.'
  return 'Issues a new link, invalidates the current one and sends it to the candidate by email.'
}

/** Regenerates the submission link. The new link is shown once, inside this dialog; closing ends it. */
export function RegenerateLinkDialog({ link, pending, error, onConfirm, onClose }: Props) {
  const [sendEmail, setSendEmail] = useState(false)
  // AC-31.23: the link opens everything the candidate entered, so a caller without all three permissions never gets it and the server always emails it.
  const { all: seesLink } = useDetailAccess()

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{link ? 'New submission link' : 'Regenerate link'}</DialogTitle>
          <DialogDescription>
            {description(link, seesLink)}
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
            {seesLink && (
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
            )}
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
              <Button type="button" disabled={pending} onClick={() => onConfirm(sendEmail || !seesLink)}>
                {pending ? 'Regenerating…' : 'Regenerate link'}
              </Button>
            </DialogFooter>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
