import { AlertDialog } from 'radix-ui'
import { useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { unsavedTexts, type UnsavedWording } from './unsaved-texts'

type Props = Readonly<{ returnFocus: Element | null | undefined; wording: UnsavedWording; onKeep: () => void; onDiscard: () => void }>

/** AC-48.14: Escape stays, and the button that stays has the focus. */
export default function UnsavedQuestion({ returnFocus, wording, onKeep, onDiscard }: Props) {
  const { title, text, keep, leave } = unsavedTexts[wording]
  // What had the focus when the question came up: the field or button to go back to.
  const [origin] = useState(() => returnFocus ?? document.activeElement)
  // A question can also go unanswered, because what it asked about is over.
  const answered = useRef(false)
  const answer = (handle: () => void) => {
    answered.current = true
    handle()
  }
  return (
    <AlertDialog.Root open onOpenChange={(open) => !open && answer(onKeep)}>
      <AlertDialog.Portal>
        <AlertDialog.Overlay className="fixed inset-0 z-50 bg-overlay" />
        <AlertDialog.Content
          onCloseAutoFocus={(event) => {
            event.preventDefault()
            // Unanswered, and the page shows what happened meanwhile: that could not take the focus from the open dialog.
            const outcome = answered.current ? null : document.querySelector<HTMLElement>('[data-outcome]')
            if (outcome) outcome.focus()
            else if (origin instanceof HTMLElement && origin.isConnected) origin.focus()
          }}
          className="fixed top-1/2 left-1/2 z-50 flex w-full max-w-md -translate-x-1/2 -translate-y-1/2 flex-col gap-4 rounded-card border border-border bg-popover p-6 text-sm text-popover-foreground shadow-lg outline-none"
        >
          <div className="flex flex-col gap-1">
            <AlertDialog.Title className="text-heading text-foreground">{title}</AlertDialog.Title>
            <AlertDialog.Description className="text-sm text-body">{text}</AlertDialog.Description>
          </div>
          <div className="flex justify-end gap-2">
            <AlertDialog.Cancel asChild>
              <Button type="button">{keep}</Button>
            </AlertDialog.Cancel>
            <Button type="button" variant="danger" onClick={() => answer(onDiscard)}>
              {leave}
            </Button>
          </div>
        </AlertDialog.Content>
      </AlertDialog.Portal>
    </AlertDialog.Root>
  )
}
