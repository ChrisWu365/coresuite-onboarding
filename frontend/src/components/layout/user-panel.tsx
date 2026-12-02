import { useQuery } from '@tanstack/react-query'
import { LogOut } from 'lucide-react'
import { api } from '@/api/client'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'

const sessionRejected = 'Your session was rejected by the server.'

/** Current user at the bottom of the sidebar, with the sign-out action. */
export function UserPanel() {
  const me = useQuery({
    queryKey: ['me'],
    queryFn: async () => {
      const { data, error, response } = await api.GET('/api/admin/me')
      if (data) return data
      // Only reached with a 401 after the API client's automatic re-sign-in has already failed once.
      if (response.status === 401) throw new Error(sessionRejected)
      throw new Error(error?.title ?? 'Could not load the current user')
    },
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
