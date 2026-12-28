// Where a sign-in brings the user back to (AC-45.16, AC-45.17).
const home = '/app'
// Segment boundaries, any letter case: the router matches paths that way.
const guardedAreas = /^\/(app|platform)(\/|$)/i

/** The address of the page the browser is on: path, filters and fragment. */
export function currentAddress(): string {
  const { pathname, search, hash } = window.location
  return pathname + search + hash
}

/**
 * The address to open after a sign-in. It comes back from the sign-in state, so it is judged as the browser would read it
 * (`URL`, not a text prefix): only a page of the workspace or the console on this origin is followed, never another site.
 */
export function safeReturnAddress(value: unknown): string {
  if (typeof value !== 'string') return home
  const origin = window.location.origin
  let url: URL
  try {
    url = new URL(value, origin)
  } catch {
    return home
  }
  if (url.origin !== origin || !guardedAreas.test(url.pathname)) return home
  return url.pathname + url.search + url.hash
}
