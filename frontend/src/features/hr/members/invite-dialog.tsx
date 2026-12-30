import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Input } from '@/components/ui/input'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { inviteMember, type MemberRole, type SiteChoice, type SiteLimit } from './members-api'
import { RoleSelect } from './role-select'
import { SiteLimitFields } from './site-limit-fields'

// 256 is the limit of the contract (`InviteMemberRequest.email`).
const schema = z.object({
  email: z.string().trim().min(1, 'Enter an email address.').max(256, 'An email address has at most 256 characters.').email('Enter a valid email address.'),
  roleId: z.string().min(1, 'Choose a role.'),
  siteLimited: z.boolean(),
  siteIds: z.array(z.string()),
})
type Values = z.infer<typeof schema>
const serverFields: (keyof Values)[] = ['email', 'roleId', 'siteIds']

type Props = Readonly<{
  roles: readonly MemberRole[]
  sites: readonly SiteChoice[]
  callerIsOwner: boolean
  onClose: () => void
  onDone: () => void
}>

/**
 * AC-33.1: email, role and whom the member will see (AC-55.2). The link goes by email only and is never shown (AC-33.7 / decision 1). A 409 shows under the email
 * field (AC-33.3), a 502 (email off or failing) in the alert at the top (AC-33.2).
 */
export function InviteDialog({ roles, sites, callerIsOwner, onClose, onDone }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '', roleId: '', siteLimited: false, siteIds: [] } })
  const { errors, isSubmitting, isDirty } = form.formState

  const [roleId, siteLimited, siteIds] = useWatch({ control: form.control, name: ['roleId', 'siteLimited', 'siteIds'] })
  const role = roles.find((candidate) => candidate.id === roleId)

  const change = (next: SiteLimit) => {
    form.clearErrors('siteIds')
    form.setValue('siteLimited', next.siteLimited, { shouldDirty: true })
    form.setValue('siteIds', next.siteIds, { shouldDirty: true })
  }

  const onSubmit = form.handleSubmit(async (values) => {
    // AC-55.3: an Owner gets no limit, also when one was ticked before the role was changed.
    const limited = values.siteLimited && roles.find((candidate) => candidate.id === values.roleId)?.limitable !== false
    try {
      await inviteMember(values.email.trim(), values.roleId, { siteLimited: limited, siteIds: limited ? values.siteIds : [] })
      onDone()
    } catch (error) {
      showServerErrors(form, error, serverFields)
    }
  })

  return (
    <FormDialog
      title="Invite member"
      description="They get an email with a link that works for 7 days. The link is never shown here."
      confirmLabel="Send invitation"
      busyLabel="Sending the invitation…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <Field id="invite-email" label="Email" error={errors.email?.message}>
        <Input
          id="invite-email"
          type="email"
          autoComplete="off"
          aria-invalid={!!errors.email}
          aria-describedby={errors.email ? 'invite-email-error' : undefined}
          {...form.register('email')}
        />
      </Field>
      <RoleSelect id="invite-role" roles={roles} registration={form.register('roleId')} error={errors.roleId?.message} ownerOnlyHint={!callerIsOwner} />
      <SiteLimitFields role={role} sites={sites} value={{ siteLimited, siteIds }} onChange={change} error={errors.siteIds?.message} />
    </FormDialog>
  )
}
