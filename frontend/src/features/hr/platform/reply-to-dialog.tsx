import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { Field } from '@/features/hr/shared/text-field'
import { showFailure, type DialogProps } from './dialog-props'
import { changeReplyTo } from './platform-api'

// Empty means none; the limit is the contract's (`ChangeTenantReplyToRequest.replyTo`).
const schema = z.object({ replyTo: z.string().trim().max(256, 'An email address has at most 256 characters.').refine((v) => v === '' || z.email().safeParse(v).success, 'Enter a valid email address.') })
type Values = z.infer<typeof schema>

/** AC-34.20: sets, changes or clears the address replies to the company's emails go to. */
export function ReplyToDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { replyTo: company.replyTo ?? '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const [clearing, setClearing] = useState(false)

  async function save(replyTo: string | null) {
    try {
      onDone(await changeReplyTo(company.id, replyTo, company.version))
    } catch (error) {
      showFailure(form, error, ['replyTo'], onStale)
    }
  }
  const onSubmit = form.handleSubmit((values) => save(values.replyTo || null))
  const clear = async () => {
    setClearing(true)
    await save(null)
    setClearing(false)
  }
  const busy = isSubmitting || clearing

  return (
    <FormDialog
      title="Change reply-to address"
      description="Replies to this company's emails to candidates and employees go here. Leave empty for none."
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={busy}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
      extra={
        company.replyTo ? (
          <Button type="button" variant="ghost" disabled={busy} onClick={() => void clear()}>
            Clear address
          </Button>
        ) : undefined
      }
    >
      <Field id="reply-to" label="Reply-to address (optional)" error={errors.replyTo?.message}>
        <Input id="reply-to" type="email" maxLength={256} autoComplete="off" aria-invalid={!!errors.replyTo} aria-describedby={errors.replyTo ? 'reply-to-error' : undefined} {...form.register('replyTo')} />
      </Field>
    </FormDialog>
  )
}
