import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { NoSitesYet } from '@/features/hr/shared/site-limit'

export type SearchState = 'changed' | 'start' | 'searching' | 'slow' | 'failed' | 'none' | 'results'

type Props = Readonly<{ state: SearchState; areas: string; people: boolean; noSites: boolean; onRetry: () => void }>

const emailHint = <p className="text-xs text-muted-foreground">To find someone by email, enter the whole address.</p>

/** What stands above the results. The words are announced by the status region of the box, not here. */
export function SearchLines({ state, areas, people, noSites, onRetry }: Props) {
  if (state === 'changed') {
    return (
      <Alert tone="info" role="presentation" title="Your access has changed">
        Search again to see what you can open now.
      </Alert>
    )
  }
  if (state === 'start') {
    return (
      <div className="flex flex-col gap-1 px-3 py-4">
        <p>Type at least 2 characters of a name.</p>
        {people && emailHint}
      </div>
    )
  }
  if (state === 'searching') return <p className="px-3 py-4 text-muted-foreground">Searching…</p>
  if (state === 'slow') {
    return (
      <div className="flex flex-wrap items-center gap-3 p-3">
        <span>Still searching…</span>
        <Button type="button" variant="secondary" size="sm" onClick={onRetry}>
          Try again
        </Button>
      </div>
    )
  }
  if (state === 'failed') {
    return (
      <div className="flex flex-wrap items-center gap-3 p-3">
        <span role="alert" className="text-danger">
          The search did not work.
        </span>
        <Button type="button" variant="secondary" size="sm" onClick={onRetry}>
          Retry
        </Button>
      </div>
    )
  }
  if (state === 'none') {
    return (
      <div className="flex flex-col gap-1 px-3 py-4">
        <p className="font-semibold text-foreground">No matches</p>
        <p>Searched: {areas}.</p>
        {people && emailHint}
        {noSites && <NoSitesYet />}
      </div>
    )
  }
  return null
}
