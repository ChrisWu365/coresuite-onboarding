import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { errorMessage } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { inviteOwner, type TenantDetail } from './platform-api'

const schema = z.object({
  email: z.string().trim().min(1, 'Enter an email address.').max(256, 'An email address has at most 256 characters.').email('Enter a valid email address.'),
  reason: z.string().trim().min(1, 'Give a reason.').max(500, 'At most 500 characters.'),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{
  company: TenantDetail
  onClose: () => void
  onDone: (company: TenantDetail) => void
  /** The email could not be sent and nothing was saved: the card says so. */
  onMailFailed: (error: PlatformApiError) => void
  /** A 409 `tenant_stale`: the page offers Reload. */
  onStale: () => void
}>

/** AC-34.17: a company that has owners takes a replacement only with a reason, kept in its history; its current owners are told by email. */
export function ReplacementDialog({ company, onClose, onDone, onMailFailed, onStale }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '', reason: '' } })
  const { errors, isSubmitting, isDirty } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      onDone(await inviteOwner(company.id, values.email, values.reason))
    } catch (error) {
      if (error instanceof PlatformApiError && error.stale) onStale()
      else if (error instanceof PlatformApiError && error.status === 502) onMailFailed(error)
      // Already a member, or an owner invitation already open: both are about the address.
      else if (error instanceof PlatformApiError && error.status === 409) form.setError('email', { message: errorMessage(error) })
      else showServerErrors(form, error, ['email', 'reason'])
    }
  })

  return (
    <FormDialog
      title="Invite a replacement owner"
      description="Use this when the owners can no longer act, for example the only owner has left and their mailbox is closed. The invitation works for 7 days."
      confirmLabel="Send invitation"
      busyLabel="Sending…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <p className="text-[13px] text-muted-foreground">The current owners keep their rights. They can revoke this invitation on their Members page.</p>
      <Field id="replacement-email" label="Email" error={errors.email?.message}>
        <Input id="replacement-email" type="email" autoComplete="off" aria-invalid={!!errors.email} aria-describedby={errors.email ? 'replacement-email-error' : undefined} {...form.register('email')} />
      </Field>
      <Field id="replacement-reason" label="Reason" hint="Kept in the company history. The current owners are told by email." error={errors.reason?.message}>
        <Textarea id="replacement-reason" rows={3} maxLength={500} aria-invalid={!!errors.reason} aria-describedby={errors.reason ? 'replacement-reason-error' : undefined} {...form.register('reason')} />
      </Field>
    </FormDialog>
  )
}
