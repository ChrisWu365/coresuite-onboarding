import { AlertDialog } from 'radix-ui'
import { useState } from 'react'
import { Button } from '@/components/ui/button'

type Props = Readonly<{ returnFocus: Element | null | undefined; onKeep: () => void; onDiscard: () => void }>

/** AC-48.14: Escape keeps editing, and "Keep editing" has the focus. */
export default function UnsavedQuestion({ returnFocus, onKeep, onDiscard }: Props) {
  // What had the focus when the question came up: the field or button to go back to.
  const [origin] = useState(() => returnFocus ?? document.activeElement)
  return (
    <AlertDialog.Root open onOpenChange={(open) => !open && onKeep()}>
      <AlertDialog.Portal>
        <AlertDialog.Overlay className="fixed inset-0 z-50 bg-overlay" />
        <AlertDialog.Content
          onCloseAutoFocus={(event) => {
            event.preventDefault()
            if (origin instanceof HTMLElement && origin.isConnected) origin.focus()
          }}
          className="fixed top-1/2 left-1/2 z-50 flex w-full max-w-md -translate-x-1/2 -translate-y-1/2 flex-col gap-4 rounded-card border border-border bg-popover p-6 text-sm text-popover-foreground shadow-lg outline-none"
        >
          <div className="flex flex-col gap-1">
            <AlertDialog.Title className="text-heading text-foreground">Discard changes?</AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-body">What you entered has not been saved.</AlertDialog.Description>
          </div>
          <div className="flex justify-end gap-2">
            <AlertDialog.Cancel asChild>
              <Button type="button">Keep editing</Button>
            </AlertDialog.Cancel>
            <Button type="button" variant="danger" onClick={onDiscard}>
              Discard changes
            </Button>
          </div>
        </AlertDialog.Content>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  )
}
