import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet'
import { Sidebar, type NavCounts } from './sidebar'

type Props = Readonly<{ open: boolean; onOpenChange: (open: boolean) => void; counts?: NavCounts }>

/** The navigation drawer below 1024 px. Loaded on first open (see `AppShell`) so the dialog stack stays out of the main chunk. */
export default function MobileDrawer({ open, onOpenChange, counts }: Props) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="left" showCloseButton={false} className="gap-0 border-border bg-background p-0 data-[side=left]:w-60 data-[side=left]:sm:max-w-60">
        <SheetTitle className="sr-only">Main menu</SheetTitle>
        <SheetDescription className="sr-only">Navigate to another page</SheetDescription>
        <Sidebar counts={counts} onNavigate={() => onOpenChange(false)} />
      </SheetContent>
    </Sheet>
  )
}
