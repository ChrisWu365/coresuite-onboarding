import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'

/** The card every public portal (candidate, H&S) shows its state in. */
export function PortalCard({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
      <h1 className="text-xl font-semibold">{title}</h1>
      {children}
    </section>
  )
}

export function PortalLoading() {
  return (
    <p role="status" className="text-sm text-slate-600">
      Loading…
    </p>
  )
}

export function PortalFailed({ onRetry, message }: Readonly<{ onRetry: () => void; message?: string }>) {
  return (
    <PortalCard title="Something went wrong">
      <p role="alert" className="text-sm text-slate-600">
        {message ?? 'We could not load your form. Please try again.'}
      </p>
      <div>
        <Button onClick={onRetry}>Try again</Button>
      </div>
    </PortalCard>
  )
}
