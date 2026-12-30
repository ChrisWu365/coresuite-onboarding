import { useForm, useWatch } from 'react-hook-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { setMemberSites, type Member, type MemberRole, type SiteChoice, type SiteLimit } from './members-api'
import { SiteLimitFields } from './site-limit-fields'

type Props = Readonly<{ member: Member; roles: readonly MemberRole[]; sites: readonly SiteChoice[]; onClose: () => void; onDone: () => void }>

/** AC-55.1: whom one member sees. Every refusal of the server stays in the dialog. */
export function LimitSitesDialog({ member, roles, sites, onClose, onDone }: Props) {
  const form = useForm<SiteLimit>({ defaultValues: { siteLimited: member.siteLimited, siteIds: member.siteIds } })
  const { errors, isSubmitting, isDirty } = form.formState
  const [siteLimited, siteIds] = useWatch({ control: form.control, name: ['siteLimited', 'siteIds'] })

  const change = (next: SiteLimit) => {
    form.clearErrors()
    form.setValue('siteLimited', next.siteLimited, { shouldDirty: true })
    form.setValue('siteIds', next.siteIds, { shouldDirty: true })
  }

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      // A request without a limit names no sites (the server answers 400 otherwise).
      await setMemberSites(member.userId, { siteLimited: values.siteLimited, siteIds: values.siteLimited ? values.siteIds : [] })
      onDone()
    } catch (error) {
      showServerErrors(form, error, ['siteIds'])
    }
  })

  return (
    <FormDialog
      title={`What ${member.email} sees`}
      description="It applies from their next request."
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <SiteLimitFields
        role={roles.find((role) => role.id === member.roleId)}
        sites={sites}
        value={{ siteLimited, siteIds }}
        onChange={change}
        error={errors.siteIds?.message}
      />
    </FormDialog>
  )
}
