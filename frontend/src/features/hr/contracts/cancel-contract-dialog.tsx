import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { cancelContract, contractsKey, type Contract } from './contracts-api'

type Props = Readonly<{ contract: Contract; onClose: () => void }>

function failureMessage(error: unknown): string {
  if (error instanceof ApiFieldError && error.status === 404) return 'This contract no longer exists.'
  return errorMessage(error)
}

/** Confirm step before a contract is cancelled. Both PDFs stay downloadable afterwards. */
export function CancelContractDialog({ contract, onClose }: Props) {
  const queryClient = useQueryClient()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()

  async function confirm() {
    setPending(true)
    setError(undefined)
    try {
      await cancelContract(contract.id)
      await queryClient.invalidateQueries({ queryKey: contractsKey(contract.employeeId) })
      onClose()
    } catch (failure) {
      setError(failureMessage(failure))
      // The contract may have changed state meanwhile: the list behind the dialog shows the truth.
      void queryClient.invalidateQueries({ queryKey: contractsKey(contract.employeeId) })
      setPending(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Cancel contract</DialogTitle>
          <DialogDescription>
            Cancel “{contract.title}”? This cannot be undone. The PDFs stay available for download.
          </DialogDescription>
        </DialogHeader>
        {error && (
          <p role="alert" className="text-sm text-rose-700">
            {error}
          </p>
        )}
        <DialogFooter>
          <Button type="button" variant="outline" disabled={pending} onClick={onClose}>
            Keep contract
          </Button>
          <Button type="button" variant="destructive" disabled={pending} onClick={() => void confirm()}>
            {pending ? 'Cancelling…' : 'Cancel contract'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
