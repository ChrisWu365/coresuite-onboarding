import type { PermissionKey } from '@/api/me-api'

// The permission that opens each admin area, by the first segment of its path. The dashboard is not listed: every member sees it.
const readByArea: Readonly<Record<string, PermissionKey>> = {
  candidates: 'candidates.read',
  employees: 'employees.read',
  contracts: 'contract_templates.read',
  'hs-documents': 'hs.read',
  sites: 'sites.read',
  'email-outbox': 'emails.read',
  'email-templates': 'emails.read',
  members: 'members.read',
}

/**
 * The one place that says which permission a page needs (AC-31.15): the menu and the page guard both ask it. `path` is a menu path
 * or a matched route id (`/candidates/$candidateId`). Undefined: any member (the dashboard, an unknown page).
 */
export function readPermissionOf(path: string): PermissionKey | undefined {
  return readByArea[path.split('/')[1] ?? '']
}

/** Whether a role holding `held` may open the page at `path` (nothing is held outside the tenant gate). */
export function canOpen(held: readonly PermissionKey[] | undefined, path: string): boolean {
  const needed = readPermissionOf(path)
  return needed === undefined || (held?.includes(needed) ?? false)
}
