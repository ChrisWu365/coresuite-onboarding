import type { FormEventHandler, ReactNode } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { useUnsaved } from '@/components/unsaved/use-unsaved'

type Props = Readonly<{
  title: string
  /** Whom or what it is about, or a consequence; never what the title and the fields already say. */
  description?: string
  confirmLabel: string
  busyLabel: string
  cancelLabel?: string
  /** `danger` for a destructive confirm button (suspending a company). */
  tone?: 'primary' | 'danger'
  /** The message about the request as a whole (a 409 `status`, a 502 `detail`), shown as the alert at the top. */
  rootError: string | undefined
  submitting: boolean
  /** No confirm button while the fields cannot be offered yet (a value that must load first). */
  notReady?: boolean
  /** The fields hold input that differs from what the dialog opened with: closing asks first (AC-48.14). */
  changed: boolean
  onClose: () => void
  onSubmit: FormEventHandler<HTMLFormElement>
  /** An extra button in the footer, before Cancel (the reply-to dialog's Clear address). */
  extra?: ReactNode
  children: ReactNode
}>

/** The dialog around a react-hook-form form (members: invite, change role; platform: rename, status, last day). Closing is blocked while saving. */
export function FormDialog({ title, description, confirmLabel, busyLabel, cancelLabel = 'Cancel', tone = 'primary', rootError, submitting, notReady = false, changed, onClose, onSubmit, extra, children }: Props) {
  const requestClose = useUnsaved(changed)
  return (
    <Dialog open onOpenChange={(open) => !open && !submitting && requestClose(onClose)}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto" {...(description ? {} : { 'aria-describedby': undefined })}>
        <form noValidate className="flex flex-col gap-4" onSubmit={onSubmit}>
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            {description && <DialogDescription>{description}</DialogDescription>}
          </DialogHeader>
          {rootError && <Alert tone="danger" title={rootError} />}
          {children}
          <DialogFooter>
            {extra}
            <Button type="button" variant="secondary" disabled={submitting} onClick={() => requestClose(onClose)}>
              {cancelLabel}
            </Button>
            {!notReady && (
              <Button type="submit" variant={tone === 'danger' ? 'danger' : 'primary'} disabled={submitting}>
                {submitting ? busyLabel : confirmLabel}
              </Button>
            )}
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
