import { useMutation } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { ActionDialog } from '@/components/ui/action-dialog'
import { Button } from '@/components/ui/button'

type Options = Readonly<{
  /** The record's name, for the dialog's title. */
  name: string
  isActive: boolean
  /** Reads the record and its list again, after a change and after a refused one. */
  refresh: () => Promise<unknown>
  reactivate: () => Promise<unknown>
  /** What the confirmation says follows, and the change itself. */
  confirm: Readonly<{ description: ReactNode; confirmLabel?: string; disabled?: boolean; deactivate: () => Promise<unknown> }>
  /** Called when the confirmation opens. */
  onOpen?: () => void
}>

/**
 * Deactivate (after a confirmation) or Reactivate (at once) on a detail page (AC-47.19 to AC-47.21). Returns the header
 * button and, to be placed in the page, the dialog and the message of a failed reactivation.
 */
export function useActivationToggle({ name, isActive, refresh, reactivate, confirm, onOpen }: Options) {
  const [confirming, setConfirming] = useState(false)
  const activate = useMutation({ mutationFn: reactivate, onSettled: refresh })
  const close = () => {
    setConfirming(false)
    void refresh()
  }

  const button = (
    <Button
      variant="secondary"
      disabled={activate.isPending}
      onClick={() => {
        if (!isActive) return activate.mutate()
        activate.reset()
        onOpen?.()
        setConfirming(true)
      }}
    >
      {isActive ? 'Deactivate' : 'Reactivate'}
    </Button>
  )
  const extras = (
    <>
      {activate.isError && (
        <p role="alert" className="text-sm text-danger">
          {errorMessage(activate.error)}
        </p>
      )}
      {confirming && (
        <ActionDialog
          title={`Deactivate ${name}`}
          description={confirm.description}
          confirmLabel={confirm.confirmLabel ?? 'Deactivate'}
          confirmDisabled={confirm.disabled}
          busyLabel="Deactivating…"
          tone="danger"
          action={confirm.deactivate}
          onClose={close}
          onDone={close}
        />
      )}
    </>
  )
  return { button, extras }
}
