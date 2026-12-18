import { Eye, EyeOff, LoaderCircle } from 'lucide-react'
import { Button } from '@/components/ui/button'
import type { Shown } from './use-shown'

/** AC-41.2: the ghost Show / Hide button of a card; `what` names it for screen readers ("tax and bank details"). Disabled while the values load. */
export function RevealToggle({ what, shown }: Readonly<{ what: string; shown: Shown<unknown> }>) {
  const open = shown.status === 'shown'
  const loading = shown.status === 'loading'
  const Icon = open ? EyeOff : Eye
  return (
    <span className="flex items-center gap-2">
      {loading && (
        <span role="status" className="flex items-center gap-1.5 text-[13px] text-muted-foreground">
          <LoaderCircle aria-hidden className="size-3.5 animate-spin" />
          Loading the details…
        </span>
      )}
      <Button type="button" variant="ghost" size="sm" aria-label={`${open ? 'Hide' : 'Show'} ${what}`} disabled={loading} onClick={shown.toggle}>
        <Icon aria-hidden />
        {open ? 'Hide' : 'Show'}
      </Button>
    </span>
  )
}

/** AC-41.6: a failed Show leaves the card hidden and says so, with a way to try again. */
export function ShowFailure({ shown }: Readonly<{ shown: Shown<unknown> }>) {
  if (shown.status !== 'failed') return null
  return (
    <div role="alert" className="flex flex-wrap items-center gap-2 text-[13px] text-danger">
      The details could not be loaded.
      <Button type="button" variant="ghost" size="sm" onClick={shown.toggle}>
        Try again
      </Button>
    </div>
  )
}
