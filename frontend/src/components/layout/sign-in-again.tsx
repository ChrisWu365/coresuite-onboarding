import type { ComponentProps, MouseEvent } from 'react'
import { currentAddress } from '@/auth/return-address'
import { reloadPage } from './page-load'

/**
 * A full page load of the page the user is on, which re-runs the auth guard from a clean state. A plain click reloads, since a
 * link to an address with a #fragment would only scroll. The href is for a new tab; it is brought up to date when the link is
 * pressed (a middle click and the context menu send no click), because filters may have changed since it was drawn.
 */
export function SignInAgain(props: ComponentProps<'a'>) {
  const refresh = (event: MouseEvent<HTMLAnchorElement>) => event.currentTarget.setAttribute('href', currentAddress())
  function follow(event: MouseEvent<HTMLAnchorElement>) {
    refresh(event)
    if (event.ctrlKey || event.metaKey || event.shiftKey) return
    event.preventDefault()
    reloadPage()
  }
  return <a {...props} href={currentAddress()} onPointerDown={refresh} onClick={follow} />
}
