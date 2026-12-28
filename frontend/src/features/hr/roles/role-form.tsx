import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { RolesApiError } from '@/api/roles-api-error'
import { errorMessage } from '@/api/api-field-error'
import { meQueryOptions } from '@/api/me-api'
import { membersQueryKey } from '@/api/query-keys'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { SheetFooter } from '@/components/ui/sheet'
import { useReportUnsaved } from '@/components/unsaved/use-unsaved'
import { Field } from '@/features/hr/shared/text-field'
import { permissionInputId, PermissionPicker } from './permission-picker'
import { effective, missingNeeds } from './permission-rules'
import { createRole, rolesQueryKey, updateRole, type PermissionInfo, type PermissionKey, type Role } from './roles-api'

// The server stays the authority (AC-35.3, AC-35.23): its answers are shown on the fields.
const schema = z.object({
  name: z.string().trim().min(1, 'Enter a name.').max(50, 'A name has at most 50 characters.'),
  permissions: z.array(z.custom<PermissionKey>()).min(1, 'Tick at least one permission.'),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{
  guard: Readonly<{ id: symbol }>
  /** The role being edited; absent creates one. */
  role: Role | undefined
  infos: readonly PermissionInfo[]
  onSaved: () => void
  /** The role was deleted meanwhile. */
  onGone: () => void
  onReload: () => void
  onCancel: () => void
  onPending: (pending: boolean) => void
}>

export function RoleForm({ guard, role, infos, onSaved, onGone, onReload, onCancel, onPending }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { name: role?.name ?? '', permissions: [...(role?.permissions ?? [])] } })
  const { errors, isSubmitting, isDirty } = form.formState
  const chosen = useWatch({ control: form.control, name: 'permissions' })
  const [failure, setFailure] = useState<'stale' | 'denied'>()
  useReportUnsaved(guard, isDirty)

  async function save({ name, permissions }: Values) {
    const { full } = effective(permissions, infos)
    const needy = infos.find((info) => missingNeeds(info, full).length > 0)
    // The message under the box already says what is missing; nothing is ticked for them (AC-35.17).
    if (needy) return document.getElementById(permissionInputId(needy.key))?.focus()
    setFailure(undefined)
    onPending(true)
    try {
      const body = { name: name.trim(), permissions: [...full] }
      await (role ? updateRole(role.id, { ...body, version: role.version }) : createRole(body))
    } catch (error) {
      onPending(false)
      return show(error)
    }
    void queryClient.invalidateQueries({ queryKey: membersQueryKey })
    // A change of the caller's own role changes what the menu and the pages allow (AC-35.6).
    if (role) void queryClient.invalidateQueries({ queryKey: meQueryOptions.queryKey })
    await queryClient.invalidateQueries({ queryKey: rolesQueryKey })
    onPending(false)
    onSaved()
  }

  function show(error: unknown) {
    const api = error instanceof RolesApiError ? error : undefined
    if (api?.status === 404) return onGone()
    if (api?.status === 409 && api.fieldErrors.version) return setFailure('stale')
    if (api?.permissionDenied) {
      // What may be ticked may have changed with the caller's role.
      void queryClient.invalidateQueries({ queryKey: rolesQueryKey })
      return setFailure('denied')
    }
    const { name, permissions } = api?.fieldErrors ?? {}
    if (name) form.setError('name', { message: name[0] })
    if (permissions) form.setError('permissions', { message: permissions[0] })
    if (!name && !permissions) form.setError('root', { message: errorMessage(error) })
  }

  return (
    <form onSubmit={(event) => void form.handleSubmit(save)(event)} noValidate className="flex min-h-0 flex-1 flex-col">
      <div className="flex flex-1 flex-col gap-3.5 overflow-y-auto px-4">
        {failure === 'stale' && (
          <Alert
            tone="danger"
            title="Someone else changed this role"
            action={
              <Button type="button" variant="secondary" size="sm" onClick={onReload}>
                Reload
              </Button>
            }
          >
            Reload to see their version. What you entered here is lost.
          </Alert>
        )}
        {failure === 'denied' && (
          <Alert tone="danger" title="You do not have permission to do this">
            The role holds a permission that you do not hold.
          </Alert>
        )}
        {errors.root && <Alert tone="danger" title={errors.root.message ?? ''} />}
        <Field id="role-name" label="Name" error={errors.name?.message}>
          <Input
            id="role-name"
            maxLength={50}
            autoComplete="off"
            aria-invalid={!!errors.name}
            aria-describedby={errors.name ? 'role-name-error' : undefined}
            {...form.register('name')}
          />
        </Field>
        {errors.permissions && (
          <p role="alert" className="text-[13px] font-medium text-danger">
            {errors.permissions.message}
          </p>
        )}
        <PermissionPicker
          infos={infos}
          chosen={chosen}
          onChange={(next) => form.setValue('permissions', next, { shouldDirty: true, shouldValidate: form.formState.isSubmitted })}
        />
      </div>
      <SheetFooter className="flex-row justify-end border-t border-border">
        {isSubmitting && (
          <p role="status" className="mr-auto self-center text-[13px] text-muted-foreground">
            Saving…
          </p>
        )}
        <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={isSubmitting}>
          {role ? 'Save changes' : 'Create role'}
        </Button>
      </SheetFooter>
    </form>
  )
}
