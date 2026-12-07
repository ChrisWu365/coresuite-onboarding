import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Props = Readonly<{ url: string; onClose: () => void }>

/** Shows the merged sample PDF in an iframe on a blob URL; the owner of the URL revokes it on close. */
export function ContractTemplatePreviewDialog({ url, onClose }: Props) {
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-4xl">
        <DialogHeader>
          <DialogTitle>Preview</DialogTitle>
          <DialogDescription>The template merged with sample data. Nothing has been saved.</DialogDescription>
        </DialogHeader>
        <iframe title="Contract preview" src={url} className="h-[70vh] w-full rounded-md border border-slate-200" />
        <DialogFooter>
          <Button variant="outline" onClick={onClose}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
