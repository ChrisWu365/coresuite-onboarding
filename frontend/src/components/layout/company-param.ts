// `/?company=<id>` is where "Open CoreSuite" on the invitation page lands (AC-33.8): the company the person just joined.
// It reaches the workspace with the address itself, through the redirect to /app and through a sign-in (AC-45.18).
const param = 'company'

/** The requested company id, taken once: it is removed from the URL so a reload or a bookmark does not repeat it. */
export function takeCompanyParam(): string | null {
  const url = new URL(window.location.href)
  const id = url.searchParams.get(param)
  if (id) {
    url.searchParams.delete(param)
    window.history.replaceState(window.history.state, '', url)
  }
  return id
}
