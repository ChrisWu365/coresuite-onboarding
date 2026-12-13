import { CircleCheck, CircleX, Clock, Lock, type LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'

/** The card every public portal step and state sits in: white, bordered, 12 px radius, no shadow. */
export function PortalCard({
  title,
  level = 1,
  meta,
  ariaLabel,
  children,
}: Readonly<{ title: string; level?: 1 | 2; /** Shown at the right of the title (a status badge). */ meta?: ReactNode; ariaLabel?: string; children: ReactNode }>) {
  const Heading = level === 1 ? 'h1' : 'h2'
  return (
    <section aria-label={ariaLabel} className="flex flex-col gap-4 rounded-[12px] border border-border bg-surface px-4 py-5">
      <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1">
        <Heading className={level === 1 ? 'text-title tracking-[-0.01em] text-foreground' : 'text-heading text-foreground'}>{title}</Heading>
        {meta && <span className="ml-auto">{meta}</span>}
      </div>
      {children}
    </section>
  )
}

const tones = {
  warning: { Icon: Clock, className: 'border-warning-border bg-warning-soft text-warning' },
  danger: { Icon: CircleX, className: 'border-danger-border bg-danger-soft text-danger' },
  success: { Icon: CircleCheck, className: 'border-success-border bg-success-soft text-success' },
  neutral: { Icon: Lock, className: 'border-neutral-border bg-neutral-soft text-neutral' },
} satisfies Record<string, { Icon: LucideIcon; className: string }>

/** A link state (expired, not valid, submitted, complete, closed, failed): one card with a 44 px tone icon, the title, the text and the action. */
export function PortalState({
  tone,
  title,
  action,
  children,
}: Readonly<{ tone: keyof typeof tones; title: string; action?: ReactNode; children?: ReactNode }>) {
  const { Icon, className } = tones[tone]
  return (
    <PortalCard title={title}>
      <span data-tone={tone} className={cn('order-first flex size-11 items-center justify-center rounded-full border', className)}>
        <Icon aria-hidden="true" className="size-[22px]" />
      </span>
      {children}
      {action}
    </PortalCard>
  )
}

export function PortalLoading() {
  return (
    <p role="status" className="p-12 text-center text-sm text-muted-foreground">
      Loading…
    </p>
  )
}

export function PortalFailed({ onRetry, message }: Readonly<{ onRetry: () => void; message?: string }>) {
  return (
    <PortalState
      tone="danger"
      title="Something went wrong"
      action={
        <Button size="lg" variant="secondary" className="w-full" onClick={onRetry}>
          Try again
        </Button>
      }
    >
      <p role="alert" className="text-sm text-body">
        {message ?? 'We could not load your form. Please try again.'}
      </p>
    </PortalState>
  )
}
