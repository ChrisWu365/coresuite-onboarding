import { fireEvent, screen, within } from '@testing-library/react'
import type { PermissionInfo, PermissionKey, Role, RolesList } from '@/features/hr/roles/roles-api'
import { mockApi } from './render-app'

/** The rules as the server sends them (`includes` is transitive), for the permissions these tests tick. */
const includes: Partial<Record<PermissionKey, PermissionKey[]>> = {
  'candidates.manage': ['candidates.read', 'contract_templates.read'],
  'hs.read': ['employees.read'],
  'hs.manage': ['hs.read', 'employees.read'],
}
const needs: Partial<Record<PermissionKey, PermissionKey[]>> = { 'candidates.manage': ['sensitive_data.read', 'health.read', 'pay.read'] }
const keys: PermissionKey[] = [
  'candidates.read',
  'candidates.manage',
  'employees.read',
  'contract_templates.read',
  'hs.read',
  'hs.manage',
  'sensitive_data.read',
  'health.read',
  'pay.read',
  'roles.manage',
]

export const infos = (lacking: readonly PermissionKey[] = []): PermissionInfo[] =>
  keys.map((key) => ({ key, includes: includes[key] ?? [], needs: needs[key] ?? [], grantable: !lacking.includes(key) }))

export const role = (id: string, name: string, permissions: PermissionKey[], over: Partial<Role> = {}): Role => ({
  id,
  name,
  isSystem: false,
  permissions,
  memberCount: 0,
  pendingInvitationCount: 0,
  editable: true,
  version: 7,
  ...over,
})

export const owner = role('r-owner', 'Owner', keys, { isSystem: true, editable: false, memberCount: 2 })
export const payroll = role('r-payroll', 'Payroll', ['employees.read', 'pay.read'], { memberCount: 2, pendingInvitationCount: 1 })
export const auditor = role('r-auditor', 'Auditor', ['employees.read'])

type Reply = { status: number; body?: unknown }

/**
 * The roles API of the fake server. `list` is read again on every GET, so a test can change it between two loads; a write is
 * answered by `writes[<METHOD> <path>]` (default: success).
 */
export function serveRoles(list: () => Partial<RolesList> = () => ({}), writes: Record<string, Reply> = {}) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, sent) => {
    calls.push({ method, path: url.pathname, body: sent })
    if (url.pathname.startsWith('/api/admin/roles') && method === 'GET') {
      return { status: 200, body: { roles: [owner, auditor, payroll], permissions: infos(), ...list() } }
    }
    return writes[`${method} ${url.pathname}`] ?? { status: method === 'DELETE' ? 204 : 200, body: method === 'DELETE' ? undefined : {} }
  })
  return { calls, writes: () => calls.filter((call) => call.method !== 'GET') }
}

export async function openSheet(button: string, name: string) {
  fireEvent.click(await screen.findByRole('button', { name: button }))
  return within(await screen.findByRole('dialog', { name }))
}

export type Sheet = Awaited<ReturnType<typeof openSheet>>
export const box = (sheet: Sheet, name: string) => sheet.getByRole<HTMLInputElement>('checkbox', { name })
export const type = (sheet: Sheet, value: string) => fireEvent.change(sheet.getByLabelText('Name'), { target: { value } })
