import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { startOffboarding } from './employees-api'

/** Mirrors the server: the date is required, the notes are optional and at most 2000 characters. */
const schema = z.object({
  offboardingDate: z
    .string()
    .min(1, 'Enter the last day.')
    .refine(isIsoDate, 'Enter a valid date.'),
  notes: z.string().max(2000, 'The notes can be at most 2000 characters.'),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{
  employeeId: string
  onDone: () => void
  /** A 409: the status changed meanwhile, so the parent shows the message and refreshes. */
  onConflict: (message: string) => void
  onClose: () => void
}>

export function StartOffboardingDialog({ employeeId, onDone, onConflict, onClose }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { offboardingDate: '', notes: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const requestClose = useUnsaved(isDirty)

  const onSubmit = form.handleSubmit(async ({ offboardingDate, notes }) => {
    try {
      await startOffboarding(employeeId, offboardingDate, notes.trim() === '' ? null : notes)
      onDone()
    } catch (error) {
      if (error instanceof ApiFieldError && error.status === 409) {
        onConflict(errorMessage(error))
        return
      }
      showServerErrors(form, error, ['offboardingDate', 'notes'])
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Start offboarding</DialogTitle>
          <DialogDescription>The employee stays in the system until the offboarding is completed.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="offboarding-date">Last day</Label>
            <Input id="offboarding-date" type="date" aria-invalid={!!errors.offboardingDate} {...form.register('offboardingDate')} />
            {errors.offboardingDate && (
              <p role="alert" className="text-xs text-danger">
                {errors.offboardingDate.message}
              </p>
            )}
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="offboarding-notes">Notes (optional)</Label>
            <Textarea id="offboarding-notes" aria-invalid={!!errors.notes} {...form.register('notes')} />
            {errors.notes && (
              <p role="alert" className="text-xs text-danger">
                {errors.notes.message}
              </p>
            )}
          </div>
          {errors.root && (
            <p role="alert" className="text-sm text-danger">
              {errors.root.message}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Starting…' : 'Start offboarding'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
