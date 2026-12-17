import { createContext, useContext } from 'react'
import type { TenantSummary } from '@/api/me-api'

/** The signed-in user's companies and the one they work in. Provided by the tenant gate; absent outside it. */
export type TenantContextValue = Readonly<{ tenants: readonly TenantSummary[]; active: TenantSummary }>

export const TenantContext = createContext<TenantContextValue | null>(null)

export const useTenants = () => useContext(TenantContext)
