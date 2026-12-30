import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { changeMemberRole, type Member, type MemberRole, type SiteChoice } from './members-api'
import { RoleSelect, startRole } from './role-select'
import { siteNames } from './site-names'

const schema = z.object({ roleId: z.string().min(1, 'Choose a role.') })
type Values = z.infer<typeof schema>

type Props = Readonly<{
  member: Member
  roles: readonly MemberRole[]
  sites: readonly SiteChoice[]
  callerIsOwner: boolean
  onClose: () => void
  onDone: () => void
}>

/** AC-33.16: the new role applies to the member's next request. A 409 `last_owner` (AC-33.17) shows as the alert at the top. */
export function ChangeRoleDialog({ member, roles, sites, callerIsOwner, onClose, onDone }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { roleId: startRole(roles, member.roleId) } })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await changeMemberRole(member.userId, values.roleId)
      onDone()
    } catch (error) {
      showServerErrors(form, error, ['roleId'])
    }
  })

  return (
    <FormDialog
      title="Change role"
      description={`${member.email} gets the new role from their next request.`}
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={false}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <RoleSelect id="change-role" roles={roles} registration={form.register('roleId')} error={errors.roleId?.message} ownerOnlyHint={!callerIsOwner} />
      {member.siteLimited && (
        <p className="text-[13px] text-body">
          This member is limited to {member.siteIds.length ? `these sites: ${siteNames(member.siteIds, sites)}` : 'no sites'}. The limit stays with the new role. Remove it
          first to make them an owner.
        </p>
      )}
    </FormDialog>
  )
}
