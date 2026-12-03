import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

// The server checks the untrimmed text against 1000 characters and requires a non-blank reason.
const schema = z.object({
  reason: z
    .string()
    .max(1000, 'Reason must be at most 1000 characters.')
    .refine((value) => value.trim().length > 0, 'Reason is required.'),
})
type FormValues = z.infer<typeof schema>

type Props = Readonly<{
  title: string
  description: string
  confirmLabel: string
  pending: boolean
  error: string | undefined
  onConfirm: (reason: string) => void
  onClose: () => void
}>

/** Collects the required reason for "request changes" and "reject". Mounted only while open. */
export function ReasonDialog({ title, description, confirmLabel, pending, error, onConfirm, onClose }: Props) {
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: { reason: '' } })
  const reasonError = form.formState.errors.reason?.message

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <form
          noValidate
          className="flex flex-col gap-4"
          onSubmit={(event) => void form.handleSubmit((values) => onConfirm(values.reason))(event)}
        >
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="review-reason">Reason</Label>
            <Textarea
              id="review-reason"
              rows={4}
              aria-invalid={!!reasonError}
              aria-describedby={reasonError ? 'review-reason-error' : undefined}
              {...form.register('reason')}
            />
            {reasonError && (
              <p id="review-reason-error" role="alert" className="text-xs text-rose-700">
                {reasonError}
              </p>
            )}
          </div>
          {error && (
            <p role="alert" className="text-sm text-rose-700">
              {error}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" disabled={pending} onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={pending}>
              {pending ? 'Saving…' : confirmLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
