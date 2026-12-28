import type { PermissionKey } from '@/api/me-api'

/** Who may open a company page: the holder of a permission (of every one in a list), or every member. */
export type PageAccess = PermissionKey | readonly PermissionKey[] | 'every-member'

declare module '@tanstack/react-router' {
  interface StaticDataRouteOption {
    /** Declared by every page route under `/app` (AC-45.5). Optional only so the other areas need none. */
    access?: PageAccess
  }
}

/**
 * The one rule for a page's declaration (AC-31.15): the page guard and the menu both ask it. A page that declares nothing
 * is refused (AC-45.5), so a forgotten declaration never opens a page. Nothing is held outside the tenant gate.
 */
export function canOpen(held: readonly PermissionKey[] | undefined, access: PageAccess | undefined): boolean {
  if (access === undefined) return false
  if (access === 'every-member') return true
  const needed = typeof access === 'string' ? [access] : access
  return held !== undefined && needed.every((permission) => held.includes(permission))
}
