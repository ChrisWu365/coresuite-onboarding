/**
 * AC-48.20: the app itself is about to replace the page (sign-in redirect, sign out, a full page load), so no "unsaved input"
 * question may show. `auth/` may not import components, so it announces here and the guard listens.
 */
type Listener = () => () => void

let listener: Listener | undefined

export function onPageEnding(next: Listener): () => void {
  listener = next
  return () => {
    if (listener === next) listener = undefined
  }
}

/** Call before leaving. The returned function is for a move that failed: it arms the guard again. */
export function pageEnding(): () => void {
  return listener?.() ?? (() => {})
}
