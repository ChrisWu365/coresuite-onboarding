import type { FormEventHandler, ReactNode } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Props = Readonly<{
  title: string
  description: string
  confirmLabel: string
  busyLabel: string
  /** The message about the request as a whole (a 409 `status`, a 502 `detail`), shown as the alert at the top. */
  rootError: string | undefined
  submitting: boolean
  onClose: () => void
  onSubmit: FormEventHandler<HTMLFormElement>
  children: ReactNode
}>

/** The dialog around a react-hook-form form of the members page (invite, change role). Closing is blocked while saving. */
export function MemberFormDialog({ title, description, confirmLabel, busyLabel, rootError, submitting, onClose, onSubmit, children }: Props) {
  return (
    <Dialog open onOpenChange={(open) => !open && !submitting && onClose()}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto">
        <form noValidate className="flex flex-col gap-4" onSubmit={onSubmit}>
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>{description}</DialogDescription>
          </DialogHeader>
          {rootError && <Alert tone="danger" title={rootError} />}
          {children}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={submitting} onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={submitting}>
              {submitting ? busyLabel : confirmLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
