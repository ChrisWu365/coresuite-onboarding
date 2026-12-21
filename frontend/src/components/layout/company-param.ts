// `/?company=<id>` is where "Open CoreSuite" on the invitation page lands (AC-33.8): the company the person just joined.
const param = 'company'
const stashKey = 'coresuite.company.requested'

function read(): string | null {
  return new URLSearchParams(window.location.search).get(param)
}

/** Keeps the requested company through the sign-in round trip (the callback returns to `/` without the query). */
export function stashCompanyParam() {
  const id = read()
  if (!id) return
  try {
    sessionStorage.setItem(stashKey, id)
  } catch {
    // Storage blocked: the request is lost, the user opens their usual company.
  }
}

/** The requested company id, taken once: it is removed from the URL (and from the stash) so a reload or a bookmark does not repeat it. */
export function takeCompanyParam(): string | null {
  let id = read()
  if (id) {
    const url = new URL(window.location.href)
    url.searchParams.delete(param)
    window.history.replaceState(window.history.state, '', url)
  }
  try {
    id ??= sessionStorage.getItem(stashKey)
    sessionStorage.removeItem(stashKey)
  } catch {
    // Storage blocked: only the URL form works.
  }
  return id
}
