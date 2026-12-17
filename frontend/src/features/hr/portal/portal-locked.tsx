import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { getPortalSummary, PortalApiError, portalQueryKey, type PortalBlock } from './portal-api'
import { PortalAgreementView } from './portal-agreement'
import { PortalInduction } from './portal-induction'
import { PortalSummaryView } from './portal-summary'
import { PortalBlocked } from './portal-states'

/**
 * The form answered 403 `locked`: the candidate is finished, so show what they submitted (AC-11.11). When the summary
 * itself says `locked` (the link expired, AC-11.10) the static "already submitted" state stays; closed / expired /
 * unknown links show their own state.
 */
export function PortalLocked({ token }: Readonly<{ token: string }>) {
  const [moved, setMoved] = useState<PortalBlock>()
  const queryClient = useQueryClient()
  const query = useQuery({
    queryKey: ['portal', token, 'summary'],
    queryFn: () => getPortalSummary(token),
    refetchOnWindowFocus: false,
  })
  const error = query.error instanceof PortalApiError ? query.error : undefined

  if (moved) return <PortalBlocked token={token} block={moved} onBlock={setMoved} />
  // AC-13.17: a candidate whose agreement is ready continues at step 2.
  if (query.data?.status === 'ContractReady') return <PortalAgreementView token={token} />
  // AC-16.1: a candidate who signed the agreement continues at step 3.
  if (query.data?.status === 'ContractSigned') return <PortalInduction token={token} />
  if (query.data) return <PortalSummaryView token={token} summary={query.data} onBlock={setMoved} />
  if (error?.block) return <PortalBlocked token={token} block={error.block} onBlock={setMoved} />
  if (query.isError) {
    return (
      <PortalFailed
        // Retry re-reads the form as well as the summary: a 409 `not_finished` means HR reopened the details
        // meanwhile, and only a fresh form answer brings the wizard back.
        onRetry={() => void queryClient.invalidateQueries({ queryKey: portalQueryKey(token) })}
        message={error?.status === 429 ? tooManyAttemptsMessage : 'We could not load your details. Please try again.'}
      />
    )
  }
  return <PortalLoading />
}
