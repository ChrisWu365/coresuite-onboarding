import { api } from '@/api/client'
import { RolesApiError } from '@/api/roles-api-error'
import type { components } from '@/api/schema'

export type RolesList = components['schemas']['RolesResponse']
export type Role = components['schemas']['RoleResponse']
export type PermissionInfo = components['schemas']['PermissionInfo']
export type PermissionKey = components['schemas']['PermissionKey']
type RoleInput = components['schemas']['CreateRoleRequest']

export const rolesQueryKey = ['roles'] as const

/** The system and custom roles, and every permission with its rules. */
export async function listRoles(): Promise<RolesList> {
  const { data, error, response } = await api.GET('/api/admin/roles')
  if (data) return data
  throw new RolesApiError(error, response.status)
}

export async function createRole(body: RoleInput): Promise<Role> {
  const { data, error, response } = await api.POST('/api/admin/roles', { body })
  if (data) return data
  throw new RolesApiError(error, response.status)
}

/** `version` is the one that was read: 409 under `errors.version` when someone else changed the role since. */
export async function updateRole(id: string, body: RoleInput & Pick<components['schemas']['UpdateRoleRequest'], 'version'>): Promise<Role> {
  const { data, error, response } = await api.PUT('/api/admin/roles/{id}', { params: { path: { id } }, body })
  if (data) return data
  throw new RolesApiError(error, response.status)
}

export async function deleteRole(id: string): Promise<void> {
  const { error, response } = await api.DELETE('/api/admin/roles/{id}', { params: { path: { id } } })
  if (!response.ok) throw new RolesApiError(error, response.status)
}
