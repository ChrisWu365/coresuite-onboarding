import { useEffect, useEffectEvent } from 'react'

const fields = 'input, textarea, select, [contenteditable]:not([contenteditable="false"])'
const overlays = '[role="dialog"], [role="alertdialog"], [role="menu"]'

/** AC-59.15: Ctrl and the character "/" (whatever keys give it), not from a field and not over a dialog or menu. */
export function useSearchShortcut(enabled: boolean, open: (from: Element | null) => void) {
  const onKeyDown = useEffectEvent((event: KeyboardEvent) => {
    if (event.key !== '/' || !event.ctrlKey || event.altKey || event.metaKey || event.isComposing) return
    if (event.target instanceof Element && event.target.closest(fields)) return
    if (document.querySelector(overlays)) return
    event.preventDefault()
    open(document.activeElement)
  })

  useEffect(() => {
    if (!enabled) return
    const listen = (event: KeyboardEvent) => onKeyDown(event)
    document.addEventListener('keydown', listen)
    return () => document.removeEventListener('keydown', listen)
  }, [enabled])
}
