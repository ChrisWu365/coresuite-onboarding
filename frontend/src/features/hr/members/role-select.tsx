import type { UseFormRegisterReturn } from 'react-hook-form'
import { NativeSelect } from '@/components/ui/native-select'
import { Field } from '@/features/hr/shared/text-field'
import type { MemberRole } from './members-api'

type Props = Readonly<{
  id: string
  roles: readonly MemberRole[]
  registration: UseFormRegisterReturn
  error: string | undefined
  /** The caller is not an Owner, so is not offered every role: the hint under the select says why. */
  ownerOnlyHint: boolean
}>

/** The roles of the company the caller may give (`assignable`); the others are not offered at all. */
export function RoleSelect({ id, roles, registration, error, ownerOnlyHint }: Props) {
  // Without the Owner role the Owner role is never assignable, so a second locked role is one with permissions the caller
  // lacks. Counted, not matched by name (02 §3).
  const lacksPermissions = roles.filter((role) => !role.assignable).length > 1
  const ownerHint = 'Only an owner can give the Owner role.'
  const hint = lacksPermissions ? `You can only give roles whose permissions you hold. ${ownerHint}` : ownerHint
  return (
    <Field id={id} label="Role" error={error} hint={ownerOnlyHint ? hint : undefined}>
      <NativeSelect id={id} aria-invalid={!!error} aria-describedby={error ? `${id}-error` : undefined} {...registration}>
        <option value="">Choose a role</option>
        {roles
          .filter((role) => role.assignable)
          .map((role) => (
            <option key={role.id} value={role.id}>
              {role.name}
            </option>
          ))}
      </NativeSelect>
    </Field>
  )
}

/**
 * The role a form starts on: `current` when the caller may give it, else none, so the user must choose. Never picked by role
 * name (02 §3): users name their own roles from slice 35.
 */
export function startRole(roles: readonly MemberRole[], current?: string): string {
  return roles.find((role) => role.assignable && role.id === current)?.id ?? ''
}
