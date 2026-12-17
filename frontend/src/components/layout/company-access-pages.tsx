import { Lock, LogOut } from 'lucide-react'
import { useEffect, useRef, type ReactNode } from 'react'
import type { TenantSummary } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { Button } from '@/components/ui/button'
import { CheckAgain } from './check-again'
import { CompanySwitcher } from './company-switcher'

/** The page of a user who cannot work right now: its own header (no sidebar, nothing of the app loads) and one card. */
function AccessPage({ title, focusTitle = false, children }: Readonly<{ title: string; focusTitle?: boolean; children: ReactNode }>) {
  // When this page replaces an open page, focus would fall to <body> and nothing would be announced: the title takes it.
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    if (focusTitle) heading.current?.focus()
  }, [focusTitle])
  return (
    <div className="min-h-dvh bg-background text-body">
      <header className="flex min-h-15 flex-wrap items-center gap-x-2.5 gap-y-2 border-b border-border px-5 py-2">
        <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
          C
        </span>
        <span className="text-heading text-foreground">CoreSuite</span>
        <div className="ml-auto flex flex-wrap items-center gap-2">
          <CompanySwitcher variant="header" />
          <Button variant="ghost" onClick={() => void signOut()}>
            <LogOut />
            Sign out
          </Button>
        </div>
      </header>
      <main className="mx-auto max-w-120 px-4 pt-16 pb-10">
        <section className="flex flex-col items-start gap-3 rounded-card border border-border bg-surface p-6">
          <span aria-hidden="true" className="flex size-11 items-center justify-center rounded-full border border-neutral-border bg-neutral-soft text-neutral">
            <Lock className="size-[22px]" />
          </span>
          <h1 ref={heading} tabIndex={-1} className="text-title tracking-[-0.01em] [overflow-wrap:anywhere] text-foreground outline-none">{title}</h1>
          {children}
        </section>
      </main>
    </div>
  )
}

/** AC-29.32 / AC-37.10 / AC-37.12: the company is suspended or expired. "Anything you had not saved was lost." only when a page was replaced. */
export function BlockedPage({ tenant, expired, lost }: Readonly<{ tenant: TenantSummary; expired: boolean; lost: boolean }>) {
  return (
    <AccessPage focusTitle={lost} title={`Access for ${tenant.name} ${expired ? 'has expired' : 'is suspended'}`}>
      <p>Nobody at this company can use CoreSuite at the moment. Your data is kept. To restore access, please contact your CoreSuite provider.</p>
      {lost && <p>Anything you had not saved was lost.</p>}
      <CheckAgain noAccessNote="There is still no access. Checked just now." hasAccess={(me) => me.tenants.some((t) => t.id === tenant.id && t.hasAccess)} />
    </AccessPage>
  )
}

/** AC-29.32 / AC-37.13: the user belongs to no company. */
export function NoCompanyPage() {
  return (
    <AccessPage title="You do not belong to a company yet.">
      <p>Ask the person who manages CoreSuite at your company to add you.</p>
      <CheckAgain noAccessNote="You have not been added yet. Checked just now." hasAccess={(me) => me.tenants.some((t) => t.hasAccess)} />
    </AccessPage>
  )
}
