import { zodResolver } from '@hookform/resolvers/zod'
import type { ReactNode } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useRefreshAfterAction } from '@/features/hr/shared/use-candidate-action'
import { Field } from '@/features/hr/shared/text-field'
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
  hint: string
  confirmLabel: string
  busyLabel: string
  cancelLabel?: string
  tone?: 'primary' | 'danger'
  children?: ReactNode
  /** The request. Its field errors show under the reason. */
  send: (reason: string) => Promise<void>
  /** A 409 for the status: the record changed meanwhile, so the parent shows the message. */
  onConflict: (message: string) => void
  /** A 400 under `outcome`: the record changed so that a reason is no longer enough. Handled like a conflict. */
  onOutcomeRequired?: () => void
  onClose: () => void
}>

/** A dialog that asks for the required reason of "close" and "request changes". Mounted only while open. */
export function ReasonDialog({ hint, send, onConflict, onOutcomeRequired, onClose, children, ...dialog }: Props) {
  const refresh = useRefreshAfterAction()
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: { reason: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const reasonError = errors.reason?.message

  const onSubmit = form.handleSubmit(async ({ reason }) => {
    try {
      await send(reason)
    } catch (error) {
      if (error instanceof ApiFieldError && error.status === 409 && error.fieldErrors.status) onConflict(errorMessage(error))
      else if (onOutcomeRequired && error instanceof ApiFieldError && error.status === 400 && error.fieldErrors.outcome) onOutcomeRequired()
      else showServerErrors(form, error, ['reason'])
    } finally {
      refresh()
    }
  })

  return (
    <FormDialog {...dialog} rootError={errors.root?.message} submitting={isSubmitting} changed={isDirty} onClose={onClose} onSubmit={(event) => void onSubmit(event)}>
      {children}
      <Field id="review-reason" label="Reason" hint={hint} error={reasonError}>
        <Textarea
          id="review-reason"
          rows={4}
          aria-invalid={!!reasonError}
          aria-describedby={reasonError ? 'review-reason-error' : undefined}
          {...form.register('reason')}
        />
      </Field>
    </FormDialog>
  )
}
