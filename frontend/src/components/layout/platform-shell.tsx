import { useQuery } from '@tanstack/react-query'
import { LogOut } from 'lucide-react'
import type { ReactNode } from 'react'
import { meQueryOptions, setActiveTenant } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { useConfirmLeave } from '@/components/unsaved/use-unsaved'
import { ConsoleSidebar } from './console-sidebar'
import { PlatformRefused } from './platform-refused'
import { ShellFrame } from './shell-frame'

/**
 * AC-34.25 / AC-45.2: the shell of the platform console. It sits outside the tenant gate, so an administrator who belongs to
 * no company, or only to a suspended or expired one, still gets in. The pages mount only once the platform right is known.
 */
export function PlatformShell({ children }: Readonly<{ children: ReactNode }>) {
  const me = useQuery(meQueryOptions)
  const { confirmLeave } = useConfirmLeave()
  // The console works for no company: a request from here must not carry the one the workspace had open.
  setActiveTenant(null)
  const failure = me.isError && <LoadError message={me.error.message} onRetry={() => void me.refetch()} />

  if (me.data?.isPlatformAdmin) {
    const { tenants } = me.data
    return (
      <ShellFrame sidebar={(view) => <ConsoleSidebar {...view} tenants={tenants} />}>
        {failure}
        {children}
      </ShellFrame>
    )
  }
  // No sidebar for anyone else: a header with sign-out, which stays reachable while `me` loads or fails.
  return (
    <div className="min-h-dvh bg-background text-body">
      <header className="flex min-h-15 items-center gap-2.5 border-b border-border px-5 py-2">
        <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
          C
        </span>
        <span className="text-heading text-foreground">CoreSuite</span>
        <Button variant="ghost" className="ml-auto" onClick={() => confirmLeave(() => void signOut())}>
          <LogOut />
          Sign out
        </Button>
      </header>
      <main className="px-4 pt-6 pb-10 sm:px-8">
        {me.isPending && <Loading>Loading…</Loading>}
        {failure}
        {me.data && <PlatformRefused />}
      </main>
    </div>
  )
}
