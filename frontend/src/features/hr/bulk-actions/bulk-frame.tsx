import { useEffect, useRef, type MouseEvent, type ReactNode } from 'react'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/** How long a second click can follow the first and still be one double click (the usual system setting). */
const DOUBLE_CLICK_MS = 500

type Props = Readonly<{
  title: string
  /** The name of the step shown; when it changes, the focus goes to the content. */
  step: string
  /** Something is being saved: Escape and a click outside do nothing. */
  locked: boolean
  /**
   * Guards against a press that was meant for something else: it opens with the focus on the content and not on its first
   * button (an early Enter presses nothing), ignores the second click of a double click, on a button or beside the dialog, and
   * keeps the focus inside.
   */
  holdFocus?: boolean
  onClose: () => void
  onReturnFocus: () => void
  footer: ReactNode
  children: ReactNode
}>

/** The dialog of a bulk action: focus, scrolling and closing. */
export function BulkFrame({ title, step, locked, holdFocus = false, onClose, onReturnFocus, footer, children }: Props) {
  const body = useRef<HTMLDivElement>(null)
  const shown = useRef(step)
  const pressedAt = useRef(-Infinity)
  // A footer button can take the place of the one just pressed ("Activate" becomes "Stop"): the second click of a double
  // click is not meant for it. Only the second: someone hammering "Stop" (3, 4, ...) means it. A key press counts 0.
  const pressFooter = (event: MouseEvent) => {
    if (!holdFocus) return
    if (event.detail === 2) {
      event.preventDefault()
      event.stopPropagation()
    } else pressedAt.current = event.timeStamp
  }
  // The button that was pressed is gone: keep the focus inside and have the new content read.
  useEffect(() => {
    if (shown.current !== step) body.current?.focus()
    shown.current = step
  }, [step])

  return (
    <Dialog open onOpenChange={(open) => !open && !locked && onClose()}>
      <DialogContent
        className="max-h-[90dvh] max-w-lg overflow-y-auto"
        aria-describedby={undefined}
        onOpenAutoFocus={(event) => {
          if (!holdFocus) return
          event.preventDefault()
          body.current?.focus()
          // The button that opened it may have been double clicked too.
          pressedAt.current = event.timeStamp
        }}
        // The dialog changes height with the step, so that second click can also land beside it: it closes nothing.
        onPointerDownOutside={(event) => {
          if (event.detail.originalEvent.timeStamp - pressedAt.current < DOUBLE_CLICK_MS) event.preventDefault()
        }}
        // A click beside the dialog can leave the focus on the page: it comes back, also for "Stay on this page".
        onBlur={(event) => {
          if (!holdFocus || event.relatedTarget) return
          setTimeout(() => {
            if (document.activeElement === document.body) body.current?.focus()
          })
        }}
        onCloseAutoFocus={(event) => {
          event.preventDefault()
          onReturnFocus()
        }}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        {/* `data-outcome`: where the unsaved question puts the focus when what it came from is gone. */}
        <div ref={body} tabIndex={-1} data-outcome className="flex flex-col gap-4 outline-none">
          {children}
        </div>
        <DialogFooter className="flex-wrap" onClickCapture={pressFooter}>{footer}</DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
