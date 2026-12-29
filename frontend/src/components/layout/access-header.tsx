import { LogOut } from 'lucide-react'
import type { ReactNode } from 'react'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'

/** The header of a page shown instead of the app: the brand, the way to another company and Sign out. */
export function AccessHeader({ switcher }: Readonly<{ switcher: ReactNode }>) {
  return (
    <header className="flex min-h-15 flex-wrap items-center gap-x-2.5 gap-y-2 border-b border-border px-5 py-2">
      <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
        C
      </span>
      <span className="text-heading text-foreground">CoreSuite</span>
      <div className="ml-auto flex flex-wrap items-center gap-2">
        {switcher}
        <Button variant="ghost" onClick={() => void signOut()}>
          <LogOut />
          Sign out
        </Button>
      </div>
    </header>
  )
}
