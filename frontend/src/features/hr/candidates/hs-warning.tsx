import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { setupStatusKey } from '@/api/query-keys'
import { getSetupStatus } from '@/api/setup-status-api'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'

/**
 * AC-48.6 to 48.8: a warning, never a block, when this candidate would get no H&S documents. Read again each time the form
 * opens; an answer from an earlier opening is never shown.
 */
export function HsWarning() {
  const canManageHs = useCan('hs.manage')
  const status = useQuery({ queryKey: setupStatusKey, queryFn: getSetupStatus, refetchOnMount: 'always', refetchOnWindowFocus: false })

  if (!status.isFetchedAfterMount || status.isFetching) {
    return (
      <p role="status" className="text-[13px] text-muted-foreground">
        Checking the H&amp;S documents… You can already invite.
      </p>
    )
  }
  if (status.isError) {
    return (
      <div role="alert" className="flex flex-wrap items-center justify-between gap-2 rounded-card border border-border p-3 text-sm">
        <span>
          <strong className="block">Could not check the H&amp;S documents</strong>
          You can still invite this candidate.
        </span>
        <Button type="button" variant="secondary" size="sm" onClick={() => void status.refetch()}>
          Retry
        </Button>
      </div>
    )
  }
  if (status.data?.mandatoryHsDocument !== false) return null
  return (
    <div role="alert" className="flex flex-col gap-1 rounded-card border border-warning-border bg-warning-soft p-3 text-sm">
      <strong>No mandatory H&amp;S document is active</strong>
      <span>
        This candidate gets no H&amp;S documents to read during onboarding. A mandatory document added before you activate them is sent to them
        then. One added later must be assigned to them by hand.
      </span>
      {canManageHs && (
        <Link to="/app/hs-documents" className="font-semibold text-accent hover:underline">
          Go to H&amp;S documents
        </Link>
      )}
    </div>
  )
}
