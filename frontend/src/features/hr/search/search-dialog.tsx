import { Dialog } from 'radix-ui'
import type { MouseEvent } from 'react'
import { useTenants } from '@/components/layout/tenant-context'
import { SearchContent } from './search-content'
import type { SearchOption } from './search-options'

type Props = Readonly<{
  open: boolean
  /** The access version the box was opened under. */
  openedUnder: string | undefined
  onClose: () => void
  onClosed: (event: Event) => void
  onOpen: (option: SearchOption) => void
}>

// The field keeps the focus, or the arrows stop working: a press takes it away only on a button or on the field itself.
function keepFocus(event: MouseEvent) {
  if (event.button !== 0 || (event.target instanceof Element && event.target.closest('button, input'))) return
  event.preventDefault()
}

/** The box, a chunk of its own. The keyed part sits inside the dialog's content, never on it: that would run the close handler. */
export default function SearchDialog({ open, openedUnder, onClose, onClosed, onOpen }: Props) {
  const version = useTenants()?.active.accessVersion
  return (
    <Dialog.Root open={open} onOpenChange={(next) => !next && onClose()}>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-50 bg-overlay" />
        <Dialog.Content
          aria-describedby={undefined}
          onCloseAutoFocus={onClosed}
          onMouseDown={keepFocus}
          onEscapeKeyDown={(event) => {
            // Escape during composition ends the composition, not the box.
            if (event.isComposing) event.preventDefault()
          }}
          className="fixed top-[8vh] left-1/2 z-50 flex max-h-[84vh] w-[calc(100%-24px)] max-w-[600px] -translate-x-1/2 flex-col rounded-card border border-border bg-popover text-sm text-popover-foreground shadow-lg outline-none"
        >
          <Dialog.Title className="sr-only">Search</Dialog.Title>
          <SearchContent key={version} changed={version !== openedUnder} onOpen={onOpen} />
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  )
}
