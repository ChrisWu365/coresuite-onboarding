import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError } from '@/api/api-field-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { codeRefusal, oneTimeCode, useSendOnce } from '@/features/hr/shared/one-time-code'
import { TextField } from '@/features/hr/shared/text-field'
import type { DataExport } from './data-export-api'

const schema = z.object({ code: oneTimeCode })

type Props = Readonly<{
  confirm: (code: string) => Promise<DataExport>
  onClose: () => void
  onStarted: (entry: DataExport) => void
}>

/** AC-51.2: nothing starts without a current code of the authenticator app. */
export function ConfirmExportDialog({ confirm, onClose, onStarted }: Props) {
  const form = useForm({ resolver: zodResolver(schema), defaultValues: { code: '' } })
  const { errors, isSubmitting } = form.formState
  const sendOnce = useSendOnce()

  async function send({ code }: { code: string }) {
    try {
      onStarted(await confirm(code))
    } catch (error) {
      const wrongCode = error instanceof ApiFieldError ? error.fieldErrors.code?.[0] : undefined
      if (wrongCode) form.setError('code', { message: wrongCode })
      else form.setError('root', { message: codeRefusal(error) })
    }
  }

  const submit = form.handleSubmit(send)

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto">
        <form
          noValidate
          className="flex flex-col gap-4"
          onSubmit={(event) => sendOnce(event, submit)}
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
