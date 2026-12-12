import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet'
import { Sidebar } from './sidebar'

type Props = Readonly<{ open: boolean; onOpenChange: (open: boolean) => void }>

/** The navigation drawer below 1024 px. Loaded on first open (see `AppShell`) so the dialog stack stays out of the main chunk. */
export default function MobileDrawer({ open, onOpenChange }: Props) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="left" showCloseButton={false} className="gap-0 border-border bg-background p-0 data-[side=left]:w-60 data-[side=left]:sm:max-w-60">
        <SheetTitle className="sr-only">Main menu</SheetTitle>
        <SheetDescription className="sr-only">Navigate to another page</SheetDescription>
        <Sidebar onNavigate={() => onOpenChange(false)} />
      </SheetContent>
    </Sheet>
  )
}
