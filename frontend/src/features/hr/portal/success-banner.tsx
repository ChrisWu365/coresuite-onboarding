import { CircleCheck } from 'lucide-react'
import type { ReactNode } from 'react'

/** A finished-step banner (signed agreement, completed onboarding): success tone, a title and what the candidate can do next. */
export function SuccessBanner({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section aria-label={title} className="flex gap-3 rounded-card border border-success-border bg-success-soft p-3.5">
      <CircleCheck aria-hidden="true" className="size-5 shrink-0 text-success" />
      <div className="flex min-w-0 flex-1 flex-col gap-2.5">
        <h2 className="font-semibold text-foreground">{title}</h2>
        {children}
      </div>
    </section>
  )
}
