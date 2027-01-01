import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { errorMessage } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { inviteOwner, type TenantDetail } from './platform-api'

// 256 is the limit of the contract (`InviteOwnerRequest.email`).
const schema = z.object({
  email: z.string().trim().min(1, 'Enter an email address.').max(256, 'An email address has at most 256 characters.').email('Enter a valid email address.'),
})
type Values = z.infer<typeof schema>

/** AC-34.8: the email failed and nothing was saved. The server says why, and whether sending it again can help. */
export function MailFailedAlert({ error }: Readonly<{ error: PlatformApiError }>) {
  return (
    <Alert tone="danger" title="The invitation email could not be sent">
      {errorMessage(error)} Nothing was saved.
    </Alert>
  )
}

type Props = Readonly<{ companyId: string; onDone: (company: TenantDetail) => void; onConflict: () => void }>

/** The first Owner is invited by email only; the link is never shown (AC-34.8). A 409 means the company changed (an owner exists, or it is blocked): the page reads it again. */
export function OwnerInviteForm({ companyId, onDone, onConflict }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '' } })
  const [mailFailure, setMailFailure] = useState<PlatformApiError>()
  const { errors, isSubmitting, isDirty } = form.formState
  // AC-48.18: a form on the page, so it is only asked about when the page is left.
  useUnsaved(isDirty)

  const onSubmit = form.handleSubmit(async (values) => {
    setMailFailure(undefined)
    try {
      const company = await inviteOwner(companyId, values.email)
      form.reset()
      onDone(company)
    } catch (error) {
      if (error instanceof PlatformApiError && error.status === 502) setMailFailure(error)
      else {
        showServerErrors(form, error, ['email'])
        if (error instanceof PlatformApiError && error.status === 409) onConflict()
      }
    }
  })

  return (
    <form noValidate className="flex w-full max-w-105 flex-col items-start gap-3" onSubmit={(event) => void onSubmit(event)}>
      {mailFailure && <MailFailedAlert error={mailFailure} />}
      {errors.root && <Alert tone="danger" title={errors.root.message} />}
      <div className="w-full">
        <Field id="owner-email" label="Owner email" hint="They get an email with a link that works for 7 days." error={errors.email?.message}>
          <Input id="owner-email" type="email" autoComplete="off" placeholder="mere.tipene@example.com" aria-invalid={!!errors.email} aria-describedby={errors.email ? 'owner-email-error' : undefined} {...form.register('email')} />
        </Field>
      </div>
      <Button type="submit" disabled={isSubmitting}>
        {isSubmitting ? 'Sending the invitation…' : 'Send invitation'}
      </Button>
    </form>
  )
}
