import type { PermissionKey, TenantSummary } from '@/api/me-api'

/** The three system roles with the permissions the server gives them (slice 31 table); tests follow the real table, not a copy of the UI's checks. */
const reads = ['candidates.read', 'employees.read', 'contracts.read', 'contract_templates.read', 'hs.read', 'sites.read', 'emails.read'] as const satisfies readonly PermissionKey[]
const admin = [
  ...reads,
  'candidates.manage',
  'employees.manage',
  'contracts.manage',
  'contract_templates.manage',
  'hs.manage',
  'sites.manage',
  'emails.manage',
  'sensitive_data.read',
  'health.read',
  'pay.read',
  'members.read',
  'members.invite',
  'members.manage',
] as const satisfies readonly PermissionKey[]

export type SystemRole = 'Owner' | 'Admin' | 'Member'

export const permissionsOf: Record<SystemRole, readonly PermissionKey[]> = {
  Member: reads,
  Admin: admin,
  Owner: [...admin, 'roles.manage', 'sensitive_views.read', 'company_data.export'],
}

/** The role fields of a company of the test user (default Owner, so existing tests keep full access). `permissions` replaces the role's own list (a custom role). */
export function inRole(
  role: SystemRole = 'Owner',
  permissions?: readonly PermissionKey[],
): Pick<TenantSummary, 'role' | 'isOwner' | 'permissions' | 'deletionDueAt' | 'deletionOnHold' | 'siteLimited' | 'siteCount' | 'accessVersion'> {
  return { role, isOwner: role === 'Owner', permissions: [...(permissions ?? permissionsOf[role])], deletionDueAt: null, deletionOnHold: false, siteLimited: false, siteCount: 0, accessVersion: 'v1' }
}

/** AC-55.9: what `me` gives a limited member with every permission a limit allows. */
export const siteLimitedPermissions = ['employees.read', 'sites.read', 'hs.read', 'hs.manage'] as const satisfies readonly PermissionKey[]

type SignedIn = { role: SystemRole; permissions: readonly PermissionKey[] | undefined; siteCount: number | undefined }
const signedIn: SignedIn = { role: 'Owner', permissions: undefined, siteCount: undefined }

/** Makes `mockApi` (and `mockUnansweredApi`) answer `me` with this role from now on; `setup.ts` resets it to Owner after every test. */
export function signInAs(role: SystemRole, permissions?: readonly PermissionKey[]) {
  signedIn.role = role
  signedIn.permissions = permissions
  signedIn.siteCount = undefined
}

/** A member limited to `siteCount` sites (0 = sees nobody). */
export function signInLimited(siteCount = 1) {
  signInAs('Admin', siteLimitedPermissions)
  signedIn.siteCount = siteCount
}

export const resetRole = () => signInAs('Owner')

/** The role fields `me` answers with right now. */
export const currentRole = () => ({
  ...inRole(signedIn.role, signedIn.permissions),
  siteLimited: signedIn.siteCount !== undefined,
  siteCount: signedIn.siteCount ?? 0,
})
