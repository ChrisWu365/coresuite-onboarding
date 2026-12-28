import { useState, type FormEvent, type ReactNode } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Props = Readonly<{
  title: string
  description: ReactNode
  confirmLabel: string
  /** The other button's text, for an action that is itself a "cancel". */
  cancelLabel?: string
  /** The confirm button's text while the request runs. */
  busyLabel: string
  tone?: 'primary' | 'danger'
  /** While what the description states is not known yet. */
  confirmDisabled?: boolean
  /** The request. A rejection stays in the dialog; the dialog never closes while it runs. */
  action: () => Promise<unknown>
  onClose: () => void
  /** Called once `action` has resolved. */
  onDone: () => void
  /** A 409 means the thing changed meanwhile: given, the dialog hands over instead of showing the message. */
  onConflict?: (message: string) => void
}>

/**
 * A confirm / cancel dialog around one request and no input (members: remove, revoke, resend; leave company). A failure shows
 * in a danger alert at the top. Closing is blocked while the request runs. A dialog with fields uses react-hook-form instead.
 */
export function ActionDialog({ title, description, confirmLabel, cancelLabel = 'Cancel', busyLabel, tone = 'primary', confirmDisabled = false, action, onClose, onDone, onConflict }: Props) {
  const [pending, setPending] = useState(false)
  const [failure, setFailure] = useState<unknown>()

  async function submit(event: FormEvent) {
    event.preventDefault()
    setPending(true)
    setFailure(undefined)
    try {
      await action()
      onDone()
    } catch (error) {
      if (onConflict && error instanceof ApiFieldError && error.status === 409) onConflict(errorMessage(error))
      else {
        setFailure(error)
        setPending(false)
      }
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto">
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void submit(event)}>
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>{description}</DialogDescription>
          </DialogHeader>
          {failure !== undefined && <Alert tone="danger" title={errorMessage(failure)} />}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={pending} onClick={onClose}>
              {cancelLabel}
            </Button>
            <Button type="submit" variant={tone === 'danger' ? 'danger' : 'primary'} disabled={pending || confirmDisabled}>
              {pending ? busyLabel : confirmLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
