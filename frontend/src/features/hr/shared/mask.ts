/** The display masks for personal details on admin pages (slice 28, AC-28.2). Pure: the server data is never changed. */
const DOT = '•'

/** Digits beyond the last `keep` become a dot, separators stay. A value with `keep` digits or fewer is fully masked. */
export function maskDigits(value: string, keep: number): string {
  const total = (value.match(/\d/g) ?? []).length
  const visibleFrom = total <= keep ? Infinity : total - keep
  let seen = 0
  return value.replace(/\d/g, (digit) => (seen++ < visibleFrom ? DOT : digit))
}

/** `2026-03-01` → `•• ••• 2026`; anything that is not an ISO date is fully masked. */
export function maskDate(iso: string): string {
  const year = /^(\d{4})-\d{2}-\d{2}/.exec(iso)?.[1]
  return `•• ••• ${year ?? '••••'}`
}

/** Keeps only the part after the last comma: `1 Queen Street, Auckland` → `•••, Auckland`; no comma → `•••`. */
export function maskAddress(address: string): string {
  const comma = address.lastIndexOf(',')
  const rest = comma < 0 ? '' : address.slice(comma + 1).trim()
  return rest ? `${DOT.repeat(3)}, ${rest}` : DOT.repeat(3)
}

/** IPv4 keeps its first two parts, IPv6 its first group; anything else is fully masked. */
export function maskIp(ip: string): string {
  const v4 = /^(\d{1,3})\.(\d{1,3})\.\d{1,3}\.\d{1,3}$/.exec(ip)
  if (v4) return `${v4[1]}.${v4[2]}.${DOT.repeat(3)}.${DOT.repeat(3)}`
  const group = ip.includes(':') ? ip.split(':')[0] : ''
  return group ? `${group}:${DOT.repeat(3)}` : DOT.repeat(3)
}

/** Keeps the first word: `Mozilla/5.0 (Windows NT 10.0)` → `Mozilla/5.0 •••`. */
export function maskUserAgent(userAgent: string): string {
  const first = userAgent.trim().split(/\s+/)[0]
  return first ? `${first} ${DOT.repeat(3)}` : DOT.repeat(3)
}
