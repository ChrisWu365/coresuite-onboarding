import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Props = Readonly<{
  siteName: string
  count: number
  pending: boolean
  onConfirm: () => void
  onCancel: () => void
}>

export function DeactivateSiteDialog({ siteName, count, pending, onConfirm, onCancel }: Props) {
  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onCancel()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Deactivate site</DialogTitle>
          <DialogDescription>
            {siteName} has {count} active {count === 1 ? 'assignment' : 'assignments'}. Deactivating it will end all{' '}
            {count} active {count === 1 ? 'assignment' : 'assignments'}.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button type="button" variant="secondary" disabled={pending} onClick={onCancel}>
            Cancel
          </Button>
          <Button type="button" variant="danger" disabled={pending} onClick={onConfirm}>
            {pending ? 'Deactivating…' : 'Deactivate and end assignments'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
