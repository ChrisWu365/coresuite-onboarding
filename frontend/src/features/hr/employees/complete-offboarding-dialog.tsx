import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { completeOffboarding } from './employees-api'

type Props = Readonly<{
  employeeId: string
  onDone: () => void
  /** A 409: the status changed meanwhile, so the parent shows the message and refreshes. */
  onConflict: (message: string) => void
  onClose: () => void
}>

/** Confirms completing the offboarding: the employee becomes Inactive and its site assignments end. */
export function CompleteOffboardingDialog({ employeeId, onDone, onConflict, onClose }: Props) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()

  async function confirm() {
    setPending(true)
    setError(undefined)
    try {
      await completeOffboarding(employeeId)
      onDone()
    } catch (failure) {
      if (failure instanceof ApiFieldError && failure.status === 409) {
        onConflict(errorMessage(failure))
        return
      }
      setError(errorMessage(failure))
      setPending(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Complete offboarding</DialogTitle>
          <DialogDescription>
            The employee becomes Inactive and all active site assignments end. This cannot be undone.
          </DialogDescription>
        </DialogHeader>
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
        <DialogFooter>
          <Button type="button" variant="secondary" disabled={pending} onClick={onClose}>
            Cancel
          </Button>
          <Button type="button" variant="danger" disabled={pending} onClick={() => void confirm()}>
            {pending ? 'Completing…' : 'Confirm completion'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
