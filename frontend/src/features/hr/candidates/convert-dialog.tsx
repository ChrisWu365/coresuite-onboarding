import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Props = Readonly<{
  candidateName: string
  pending: boolean
  error: string | undefined
  onConfirm: () => void
  onClose: () => void
}>

export function ConvertDialog({ candidateName, pending, error, onConfirm, onClose }: Props) {
  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Convert to employee</DialogTitle>
          <DialogDescription>
            This creates an employee record for {candidateName}. It cannot be undone, and the candidate's
            documents can no longer be changed.
          </DialogDescription>
        </DialogHeader>
        {error && (
          <p role="alert" className="text-sm text-rose-700">
            {error}
          </p>
        )}
        <DialogFooter>
          <Button type="button" variant="outline" disabled={pending} onClick={onClose}>
            Cancel
          </Button>
          <Button type="button" disabled={pending} onClick={onConfirm}>
            {pending ? 'Converting…' : 'Convert to employee'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
