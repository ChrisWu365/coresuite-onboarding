import { Lock } from 'lucide-react'
import type { ReactNode } from 'react'

/** The frame of the public portals (candidate, H&S): a 56 px header and one centred column, no admin shell. */
export function PortalFrame({ children }: Readonly<{ children: ReactNode }>) {
  return (
    <div className="min-h-dvh bg-background text-foreground">
      <header className="flex h-14 items-center gap-2.5 border-b border-border bg-surface px-4">
        <span aria-hidden="true" className="flex size-[26px] items-center justify-center rounded-[7px] bg-accent text-xs font-bold text-on-accent">
          C
        </span>
        <span className="font-semibold">CoreSuite</span>
        <span className="ml-auto flex items-center gap-1.5 text-xs text-muted-foreground">
          <Lock aria-hidden="true" className="size-3.5" />
          Secure link
        </span>
      </header>
      <main className="mx-auto flex max-w-160 flex-col gap-4 p-4 pb-8">{children}</main>
    </div>
  )
}
