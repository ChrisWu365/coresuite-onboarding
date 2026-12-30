import type { PermissionKey } from '@/api/me-api'
import { useTenants } from './tenant-context'

/**
 * AC-31.15: whether the member's role in the open company holds every permission named. The list comes from `me` and follows
 * it when `me` is asked again; no role name is ever compared. Outside the tenant gate nothing is held. This only decides what
 * to show: the server checks every request.
 */
export function useCan(...needed: readonly PermissionKey[]): boolean {
  const held = useTenants()?.active.permissions
  return held !== undefined && needed.every((permission) => held.includes(permission))
}

/**
 * AC-55.9: whether the member sees only the people at their sites in the open company. The reduced permissions already hide
 * most of what that rules out; this is for what a permission they keep still covers for the whole company. Display only.
 */
export function useSiteLimited(): boolean {
  return useTenants()?.active.siteLimited === true
}
