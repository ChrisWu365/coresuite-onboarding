import { useQuery } from '@tanstack/react-query'
import { LogOut } from 'lucide-react'
import type { ReactNode } from 'react'
import { meQueryOptions } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { PlatformRefused } from './platform-refused'
import { switchTenant } from './tenant-choice'

/**
 * AC-34.25: the shell of the platform pages. It sits outside the tenant gate, so an administrator who belongs to no company, or
 * only to a suspended or expired one, still gets in; for that reason it has its own header instead of the sidebar. The way back
 * is offered only when the account has a company that is open.
 */
export function PlatformShell({ children }: Readonly<{ children: ReactNode }>) {
  const me = useQuery(meQueryOptions)
  const home = me.data?.tenants.find((tenant) => tenant.hasAccess)
  return (
    <div className="min-h-dvh bg-background text-body">
      <header className="flex min-h-15 flex-wrap items-center gap-x-2.5 gap-y-2 border-b border-border px-5 py-2">
        <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
          C
        </span>
        <span className="text-heading text-foreground">CoreSuite</span>
        <span className="border-l border-border-strong pl-2.5 text-sm font-medium text-body">Platform</span>
        <div className="ml-auto flex flex-wrap items-center gap-3">
          {home && (
            <Button variant="ghost" onClick={() => switchTenant(home.id)}>
              Back to {home.name}
            </Button>
          )}
          <Button variant="ghost" onClick={() => void signOut()}>
            <LogOut />
            Sign out
          </Button>
        </div>
      </header>
      <main className="px-4 pt-6 pb-10 sm:px-8">
        <div className="mx-auto max-w-[1240px]">
          {me.isPending && <Loading>Loading…</Loading>}
          {me.isError && <LoadError message={me.error.message} onRetry={() => void me.refetch()} />}
          {me.data && (me.data.isPlatformAdmin ? children : <PlatformRefused />)}
        </div>
      </main>
    </div>
  )
}
