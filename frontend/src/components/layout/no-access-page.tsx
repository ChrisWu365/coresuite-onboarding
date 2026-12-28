import { usePageTitle } from './use-page-title'
import { Link } from '@tanstack/react-router'
import { Lock } from 'lucide-react'
import { Button } from '@/components/ui/button'

/** AC-31.15: shown inside the shell in place of a page the member's role cannot read. The page itself never mounts, so it sends no request. */
export function NoAccessPage() {
  usePageTitle('No access')
  return (
    <section className="mx-auto my-10 flex max-w-120 flex-col items-start gap-3 rounded-card border border-border bg-surface p-6">
      <span aria-hidden="true" className="flex size-11 items-center justify-center rounded-full border border-neutral-border bg-neutral-soft text-neutral">
        <Lock className="size-[22px]" />
      </span>
      <h1 className="text-title tracking-[-0.01em] text-foreground">You do not have access to this page.</h1>
      <p>Your role at this company does not include it. Ask an owner if you need it.</p>
      <Button variant="secondary" asChild>
        <Link to="/app">Go to the dashboard</Link>
      </Button>
    </section>
  )
}
