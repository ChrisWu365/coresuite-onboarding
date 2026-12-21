import { useQuery } from '@tanstack/react-query'
import { CircleAlert, LogIn, LogOut, ShieldCheck } from 'lucide-react'
import { meQueryOptions } from '@/api/me-api'
import { MeApiError } from '@/api/me-api-error'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'
import { Loading } from '@/components/ui/loading'
import { LeaveCompany } from './leave-company'
import { RailTip } from './rail-tip'
import { useTenants } from './tenant-context'

/** Current user at the bottom of the sidebar, with the sign-out action; the icon rail shows only the sign-out button. */
export function UserPanel({ collapsed = false }: Readonly<{ collapsed?: boolean }>) {
  const me = useQuery(meQueryOptions)
  const role = useTenants()?.active.role // AC-31.16: the role in the open company

  const signOutButton = (
    <Button variant="ghost" size="icon" aria-label="Sign out" className="group relative" onClick={() => void signOut()}>
      <LogOut />
      {collapsed && <RailTip label="Sign out" />}
    </Button>
  )

  // AC-32.6: /account/security is a server-rendered page behind Caddy, so a plain link (a full page load), not a router link.
  const accountLink = (
    <a href="/account/security" aria-label="Account security" className="group relative flex size-9 flex-none items-center justify-center rounded-control text-muted-foreground hover:bg-accent-soft hover:text-accent">
      <ShieldCheck aria-hidden="true" className="size-4" />
      {collapsed && <RailTip label="Account security" />}
    </a>
  )

  const signInAgain = me.isError && me.error instanceof MeApiError && me.error.status === 401

  return (
    <div className="border-t border-border">
      <div className={collapsed ? 'flex justify-center pt-2' : 'px-3 pt-2'}>
        <LeaveCompany collapsed={collapsed} />
      </div>
      <div className={collapsed ? 'flex flex-col items-center gap-1 py-3' : 'flex items-center gap-2.5 py-3 pr-3 pl-4'}>
        {!collapsed && (
          <>
            {me.data && (
              <span
                aria-hidden="true"
                className="flex size-8 flex-none items-center justify-center rounded-full bg-accent-soft text-xs font-semibold text-accent"
              >
                {me.data.email.slice(0, 2).toUpperCase()}
              </span>
            )}
            <div className="min-w-0 flex-1">
              {me.isPending && <Loading compact />}
              {me.isError && <p className="text-sm text-danger">{me.error.message}</p>}
              {signInAgain && (
                // A plain link on purpose: a full page load re-runs the auth guard from a clean state.
                <a href="/" className="text-sm font-medium text-accent hover:underline">
                  Sign in again
                </a>
              )}
              {me.data && (
                <>
                  <p className="truncate text-[13px] font-semibold text-foreground" title={me.data.email}>
                    {me.data.email}
                  </p>
                  <p className="truncate text-xs text-muted-foreground">{role}</p>
                </>
              )}
            </div>
          </>
        )}
        {collapsed && me.isError && (
          // The icon rail keeps the load error and the way back to sign-in, as icons with the text as name and tooltip.
          <>
            <span role="img" tabIndex={0} aria-label={me.error.message} className="group relative flex size-8 items-center justify-center text-danger">
              <CircleAlert aria-hidden="true" className="size-4" />
              <RailTip label={me.error.message} />
            </span>
            {signInAgain && (
              <a href="/" aria-label="Sign in again" className="group relative flex size-8 items-center justify-center rounded-control text-accent hover:bg-accent-soft">
                <LogIn aria-hidden="true" className="size-4" />
                <RailTip label="Sign in again" />
              </a>
            )}
          </>
        )}
        {accountLink}
        {signOutButton}
      </div>
    </div>
  )
}
