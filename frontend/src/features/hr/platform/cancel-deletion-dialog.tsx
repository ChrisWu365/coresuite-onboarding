import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import type { DialogProps } from './dialog-props'
import { cancelDeletion } from './platform-api'

type Failure = Readonly<{ title: string; text?: string }>

// AC-60.7: after the deletion it is 404; while it runs the request may have to wait or give up.
function failureOf(error: unknown): Failure {
  const status = error instanceof ApiFieldError ? error.status : undefined
  if (status === 404) return { title: 'This company was already deleted', text: 'It is on the list of deleted companies.' }
  if (status === undefined || status >= 500) return { title: 'The deletion could not be cancelled', text: 'It may be running right now. Try again.' }
  return { title: errorMessage(error) }
}

/** AC-60.7: the safe direction, so no code is asked. */
export function CancelDeletionDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const [busy, setBusy] = useState(false)
  const [failure, setFailure] = useState<Failure>()

  async function cancel() {
    setBusy(true)
    setFailure(undefined)
    try {
      onDone(await cancelDeletion(company.id, company.version))
    } catch (error) {
      // Changed meanwhile, or no longer leaving: the page reads it again.
      if (error instanceof PlatformApiError && error.status === 409) onStale()
      else setFailure(failureOf(error))
      setBusy(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !busy && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Cancel the deletion?</DialogTitle>
          <DialogDescription>The company goes back to the status it had before, with the same last day. We email every member. If it is open then, emails that waited are sent.</DialogDescription>
        </DialogHeader>
        {failure && (
          <Alert tone="danger" title={failure.title}>
            {failure.text}
          </Alert>
        )}
        <DialogFooter>
          <Button variant="secondary" disabled={busy} onClick={onClose}>
            Go back
          </Button>
          <Button disabled={busy} onClick={() => void cancel()}>
            Cancel the deletion
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
