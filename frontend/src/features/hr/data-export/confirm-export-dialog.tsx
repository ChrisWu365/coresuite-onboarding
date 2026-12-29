import { zodResolver } from '@hookform/resolvers/zod'
import { useRef } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { TextField } from '@/features/hr/shared/text-field'
import type { DataExport } from './data-export-api'

// Authenticator apps show the code in two groups, so pasted blanks are removed.
const schema = z.object({
  code: z
    .string()
    .transform((value) => value.replaceAll(/\s/g, ''))
    .pipe(z.string().regex(/^\d{6}$/, 'Type the 6 digits your authenticator app shows.')),
})

// The 409 message is under `status`; a 503 may carry only its title.
function refusal(error: unknown) {
  if (error instanceof ApiFieldError && error.status === 503) return error.fieldErrors.status?.[0] ?? error.message
  return errorMessage(error)
}

type Props = Readonly<{
  confirm: (code: string) => Promise<DataExport>
  onClose: () => void
  onStarted: (entry: DataExport) => void
}>

/** AC-51.2: nothing starts without a current code of the authenticator app. */
export function ConfirmExportDialog({ confirm, onClose, onStarted }: Props) {
  const form = useForm({ resolver: zodResolver(schema), defaultValues: { code: '' } })
  const { errors, isSubmitting } = form.formState
  // Set before anything is awaited, so a double click sends one request: a second one would use up the code.
  const sending = useRef(false)

  async function send({ code }: { code: string }) {
    try {
      onStarted(await confirm(code))
    } catch (error) {
      const wrongCode = error instanceof ApiFieldError ? error.fieldErrors.code?.[0] : undefined
      if (wrongCode) form.setError('code', { message: wrongCode })
      else form.setError('root', { message: refusal(error) })
    }
  }

  const submit = form.handleSubmit(send)

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto">
        <form
          noValidate
          className="flex flex-col gap-4"
          onSubmit={(event) => {
            event.preventDefault()
            if (sending.current) return
            sending.current = true
            void submit().finally(() => {
              sending.current = false
            })
          }}
        >
          <DialogHeader>
            <DialogTitle>Confirm that it is you</DialogTitle>
            <DialogDescription>Type the code your authenticator app shows now. If you just used it to sign in, wait for the next one.</DialogDescription>
          </DialogHeader>
          {errors.root && <Alert tone="danger" title={errors.root.message} />}
          <TextField
            id="export-code"
            label="6-digit code"
            inputMode="numeric"
            autoComplete="one-time-code"
            registration={form.register('code')}
            error={errors.code?.message}
          />
          {isSubmitting && (
            <p role="status" className="text-[13px] text-muted-foreground">
              Checking the code…
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              Start the download
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
