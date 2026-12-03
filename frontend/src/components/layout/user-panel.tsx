import { useQuery } from '@tanstack/react-query'
import { LogOut } from 'lucide-react'
import { getCurrentUser, sessionRejected } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'

/** Current user at the bottom of the sidebar, with the sign-out action. */
export function UserPanel() {
  const me = useQuery({
    queryKey: ['me'],
    queryFn: getCurrentUser,
    // Neither a 401 nor a 403 (signed in without the Admin role) fixes itself on retry.
    retry: false,
  })

  return (
    <div className="flex items-center gap-2 border-t border-slate-200/80 p-3">
      <div className="min-w-0 flex-1">
        {me.isPending && <p className="text-sm text-slate-500">Loading…</p>}
        {me.isError && <p className="text-sm text-rose-700">{me.error.message}</p>}
        {me.isError && me.error.message === sessionRejected && (
          // A plain link on purpose: a full page load re-runs the auth guard from a clean state.
          <a href="/" className="text-sm font-medium text-indigo-600 hover:underline">
            Sign in again
          </a>
        )}
        {me.data && (
          <>
            <p className="truncate text-sm font-medium" title={me.data.email}>
              {me.data.email}
            </p>
            <p className="truncate text-xs text-slate-500">{me.data.roles.join(', ')}</p>
          </>
        )}
      </div>
      <Button variant="ghost" size="icon" aria-label="Sign out" title="Sign out" onClick={() => void signOut()}>
        <LogOut className="size-4" />
      </Button>
    </div>
  )
}
