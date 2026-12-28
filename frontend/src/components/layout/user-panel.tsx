import { useQuery } from '@tanstack/react-query'
import { CircleAlert, LogIn } from 'lucide-react'
import { lazy, Suspense } from 'react'
import { meQueryOptions } from '@/api/me-api'
import { MeApiError } from '@/api/me-api-error'
import { Loading } from '@/components/ui/loading'
import { AccountTrigger } from './account-trigger'
import { RailTip } from './rail-tip'
import { SignInAgain } from './sign-in-again'
import { useTenants } from './tenant-context'

// The dropdown (Radix) is a chunk of its own, like the workspace menu.
const AccountMenu = lazy(() => import('./account-menu'))

/** The bottom of a sidebar: the account menu, under the loading state or load error of `me`. */
export function UserPanel({ collapsed = false }: Readonly<{ collapsed?: boolean }>) {
  const me = useQuery(meQueryOptions)
  const company = useTenants()?.active // none in the console
  const trigger = { email: me.data?.email, role: company ? company.role : 'Platform administrator', collapsed } // AC-31.16
  const signInAgain = me.isError && me.error instanceof MeApiError && me.error.status === 401

  return (
    <div className={collapsed ? 'flex flex-col items-center gap-1 border-t border-border py-3' : 'border-t border-border px-3 py-2'}>
      {!collapsed && me.isPending && <Loading compact />}
      {!collapsed && me.isError && (
        <div className="px-1 pb-1">
          <p className="text-sm text-danger">{me.error.message}</p>
          {signInAgain && <SignInAgain className="text-sm font-medium text-accent hover:underline">Sign in again</SignInAgain>}
        </div>
      )}
      {collapsed && me.isError && (
        // The icon rail keeps the load error and the way back to sign-in, as icons with the text as name and tooltip.
        <>
          <span role="img" tabIndex={0} aria-label={me.error.message} className="group relative flex size-8 items-center justify-center text-danger">
            <CircleAlert aria-hidden="true" className="size-4" />
            <RailTip label={me.error.message} />
          </span>
          {signInAgain && (
            <SignInAgain aria-label="Sign in again" className="group relative flex size-8 items-center justify-center rounded-control text-accent hover:bg-accent-soft">
              <LogIn aria-hidden="true" className="size-4" />
              <RailTip label="Sign in again" />
            </SignInAgain>
          )}
        </>
      )}
      <Suspense fallback={<AccountTrigger {...trigger} disabled />}>
        <AccountMenu {...trigger} company={company?.name} />
      </Suspense>
    </div>
  )
}
