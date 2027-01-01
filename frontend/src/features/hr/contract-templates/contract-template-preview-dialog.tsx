import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { SampleDataChip } from '@/features/hr/shared/context-chips'

type Props = Readonly<{ url: string; onClose: () => void }>

/** Shows the merged sample PDF in an iframe on a blob URL; the owner of the URL revokes it on close. */
export function ContractTemplatePreviewDialog({ url, onClose }: Props) {
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-4xl">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <DialogTitle>Preview</DialogTitle>
            <DialogDescription>
              <SampleDataChip />
            </DialogDescription>
          </div>
        </DialogHeader>
        <iframe title="Contract preview" src={url} className="h-[70vh] w-full rounded-control border border-dashed border-border" />
        <DialogFooter>
          <Button variant="secondary" onClick={onClose}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
