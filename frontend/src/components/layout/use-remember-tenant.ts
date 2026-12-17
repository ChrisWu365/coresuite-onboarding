import { useEffect } from 'react'
import { rememberTenant, rememberTenantInBrowser } from './tenant-choice'

/**
 * AC-37.9: "used last in this browser" is this tab's company from the moment the page loads and again whenever the tab
 * is back in front, because another tab may have switched company meanwhile and a record opened in a new tab must open
 * in the company the user is looking at.
 */
export function useRememberTenant(id: string | undefined) {
  useEffect(() => {
    if (!id) return
    const remember = () => rememberTenantInBrowser(id)
    const onVisibility = () => {
      if (document.visibilityState === 'visible') remember()
    }
    rememberTenant(id)
    window.addEventListener('focus', remember)
    document.addEventListener('visibilitychange', onVisibility)
    return () => {
      window.removeEventListener('focus', remember)
      document.removeEventListener('visibilitychange', onVisibility)
    }
  }, [id])
}
