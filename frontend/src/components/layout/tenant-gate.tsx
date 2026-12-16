import { useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { meQueryOptions, setActiveTenant } from '@/api/me-api'
import { MeApiError } from '@/api/me-api-error'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'

/**
 * Holds the whole admin app until the signed-in user is known: the work company is the first of the user's companies
 * (the server sorts them by name), and no page query may run before the API client knows it.
 */
export function TenantGate({ children }: Readonly<{ children: ReactNode }>) {
  const me = useQuery(meQueryOptions)

  if (me.isPending) return <Loading>Loading your company…</Loading>
  if (me.isError) {
    const rejected = me.error instanceof MeApiError && me.error.status === 401
    return (
      <div className="flex flex-col items-center gap-3">
        <LoadError message={me.error.message} onRetry={() => void me.refetch()} />
        {rejected && (
          // A plain link on purpose: a full page load re-runs the auth guard from a clean state.
          <a href="/" className="text-sm font-medium text-accent hover:underline">
            Sign in again
          </a>
        )}
      </div>
    )
  }

  const tenant = me.data.tenants[0]
  if (!tenant) {
    setActiveTenant(null)
    return (
      <div className="flex flex-col items-center gap-3 p-12 text-center">
        <p className="text-sm text-foreground">You do not belong to a company yet.</p>
        <Button variant="secondary" size="sm" onClick={() => void signOut()}>
          Sign out
        </Button>
      </div>
    )
  }
  // Set while rendering, before the children's first render, so none of their requests can run without it.
  setActiveTenant(tenant.id)
  return children
}
