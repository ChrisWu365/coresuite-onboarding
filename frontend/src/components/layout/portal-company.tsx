import { createContext, useContext, useEffect, type Dispatch, type SetStateAction } from 'react'

/** The portal frame's header shows the company name a page reports (AC-34.21); the frame provides the setter. */
export const PortalCompanyContext = createContext<Dispatch<SetStateAction<string | undefined>>>(() => {})

/**
 * A portal page reports the company of its link. Pass `undefined` for an unknown, expired or unavailable link, so the
 * header names no company and nothing says whether it exists.
 */
export function usePortalCompany(name: string | null | undefined) {
  const set = useContext(PortalCompanyContext)
  useEffect(() => {
    set(name || undefined)
    return () => set(undefined)
  }, [name, set])
}
