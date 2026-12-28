import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Check, X } from 'lucide-react'
import type { ReactNode } from 'react'
import { nextToActivateKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { getNextToActivate } from './next-to-activate-api'

type Props = Readonly<{
  /** The person who was just activated. */
  name: string
  onDismiss: () => void
  /** "Assign to a site": composed by the route, because it belongs to another feature. */
  assign?: ReactNode
}>

/** AC-48.9 to 48.13: what HR can do after an activation. It stays usable when the next candidate cannot be loaded. */
export function ActivationMessage({ name, onDismiss, assign }: Props) {
  const canManage = useCan('candidates.manage')
  const { personal } = useDetailAccess()
  // Nothing is kept: the numbers are read again each time the message shows, and never name the person just activated.
  const next = useQuery({ queryKey: nextToActivateKey, queryFn: getNextToActivate, enabled: canManage && personal, gcTime: 0 })
  const data = next.isError ? undefined : next.data
  const ready = Number(data?.ready ?? 0)
  const expired = Number(data?.visaExpired ?? 0)

  return (
    <div role="status" className="flex flex-wrap items-center gap-3 rounded-card border border-border bg-surface px-4 py-3">
      <Check aria-hidden="true" className="size-[18px] shrink-0 text-success" />
      <div className="min-w-0 flex-[1_1_260px]">
        <p className="font-semibold">{`${name} is now an active employee`}</p>
        {data && (
          <p className="text-[13px] text-muted-foreground">
            {ready > 0 ? `${data.fullName} has waited longest.` : 'Nobody else can be activated now.'}
            {expired > 0 && (
              <>
                {` ${expired} more cannot be activated because their work visa has expired. `}
                <Link to="/app/candidates" search={{ status: 'ReadyForActivation' }} className="font-semibold text-accent hover:underline">
                  Show ready candidates
                </Link>
              </>
            )}
          </p>
        )}
      </div>
      <div className="flex flex-wrap gap-2">
        {assign}
        {data?.candidateId && (
          <Button asChild size="sm">
            <Link to="/app/candidates/$candidateId" params={{ candidateId: data.candidateId }}>
              {`Next candidate to activate (${ready})`}
            </Link>
          </Button>
        )}
      </div>
      <Button type="button" variant="ghost" size="sm" aria-label="Dismiss" onClick={onDismiss}>
        <X className="size-4" />
      </Button>
    </div>
  )
}
