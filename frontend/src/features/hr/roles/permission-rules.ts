import type { PermissionInfo, PermissionKey } from './roles-api'

/**
 * What a choice of permissions amounts to, by the rules the server sent: everything held (`full`) and, for an included
 * permission, the one that brings it (the most direct one, since `includes` is transitive).
 */
export function effective(chosen: readonly PermissionKey[], infos: readonly PermissionInfo[]) {
  const picked = infos.filter((info) => chosen.includes(info.key))
  const full = new Set<PermissionKey>(picked.flatMap((info) => [info.key, ...info.includes]))
  const holders = infos.filter((info) => full.has(info.key)).sort((a, b) => a.includes.length - b.includes.length)
  const includedBy = new Map<PermissionKey, PermissionKey>()
  for (const { key } of infos) {
    const holder = holders.find((info) => info.key !== key && info.includes.includes(key))
    if (holder) includedBy.set(key, holder.key)
  }
  return { full, includedBy }
}

/** The permissions `info` needs that are not held; none while `info` itself is not held. */
export function missingNeeds(info: PermissionInfo, full: ReadonlySet<PermissionKey>): PermissionKey[] {
  return full.has(info.key) ? info.needs.filter((need) => !full.has(need)) : []
}
