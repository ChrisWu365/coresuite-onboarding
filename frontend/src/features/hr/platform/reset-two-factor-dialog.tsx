import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Textarea } from '@/components/ui/textarea'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { resetMemberTwoFactor, type PlatformMember } from './platform-api'

const schema = z.object({ reason: z.string().trim().min(1, 'Give a reason.').max(500, 'At most 500 characters.') })
type Values = z.infer<typeof schema>

type Props = Readonly<{ companyId: string; member: PlatformMember; onClose: () => void; onDone: () => void }>

/** AC-34.24: the reason is required and kept in the history; a 409 (own account, nothing to reset) lands in the alert. */
export function ResetTwoFactorDialog({ companyId, member, onClose, onDone }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { reason: '' } })
  const { errors, isSubmitting, isDirty } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await resetMemberTwoFactor(companyId, member.userId, values.reason)
      onDone()
    } catch (error) {
      showServerErrors(form, error, ['reason'])
    }
  })

  return (
    <FormDialog
      title="Reset two-factor sign-in"
      description={`Reset two-factor sign-in for ${member.email}? Their sessions end everywhere, in every company they belong to. They are told by email and set up a new authenticator at their next sign-in with their password.`}
      confirmLabel="Reset two-factor"
      busyLabel="Resetting…"
      tone="danger"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <Field id="reset-reason" label="Reason" hint="Kept in the company history." error={errors.reason?.message}>
        <Textarea id="reset-reason" rows={3} maxLength={500} aria-invalid={!!errors.reason} aria-describedby={errors.reason ? 'reset-reason-error' : undefined} {...form.register('reason')} />
      </Field>
    </FormDialog>
  )
}
