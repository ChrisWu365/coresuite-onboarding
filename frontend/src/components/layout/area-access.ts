import type { PermissionKey } from '@/api/me-api'

/** Who may open a company page: the holder of a read permission, or every member. */
export type PageAccess = PermissionKey | 'every-member'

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
  return access === 'every-member' || (held?.includes(access) ?? false)
}
