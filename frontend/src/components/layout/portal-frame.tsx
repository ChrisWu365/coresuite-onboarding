import { Lock } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { PortalCompanyContext } from './portal-company'

/** The frame of the public portals (candidate, H&S): a 56 px header and one centred column, no admin shell. The header names the company once the page knows it (AC-34.21). */
export function PortalFrame({ children }: Readonly<{ children: ReactNode }>) {
  const [company, setCompany] = useState<string>()
  return (
    <PortalCompanyContext value={setCompany}>
      <div className="min-h-dvh bg-background text-foreground">
        <header className="flex h-14 items-center gap-2.5 border-b border-border bg-surface px-4">
          <span aria-hidden="true" className="flex size-[26px] items-center justify-center rounded-[7px] bg-accent text-xs font-bold text-on-accent">
            C
          </span>
          <span className="font-semibold">CoreSuite</span>
          {company && <span className="min-w-0 border-l border-border-strong pl-2.5 text-sm font-medium text-body [overflow-wrap:anywhere]">{company}</span>}
          <span className="ml-auto flex flex-none items-center gap-1.5 text-xs text-muted-foreground">
            <Lock aria-hidden="true" className="size-3.5" />
            Secure link
          </span>
        </header>
        <main className="mx-auto flex max-w-160 flex-col gap-4 p-4 pb-8">{children}</main>
      </div>
    </PortalCompanyContext>
  )
}
