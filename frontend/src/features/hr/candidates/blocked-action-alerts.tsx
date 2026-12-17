import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import type { CandidateDetail } from './candidates-api'
import { joinTopics } from '@/features/hr/shared/join-topics'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { canActivate, canDecide } from './candidate-rules'

/**
 * AC-31.20: a member who may manage candidates but lacks one of the three permissions cannot approve, and the page says
 * what is missing instead of only leaving the button out. Shown while the candidate is in review; without `candidates.manage` nothing is.
 */
export function ApproveBlockedAlert({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const canManage = useCan('candidates.manage')
  const { personal, health, pay, all } = useDetailAccess()
  if (!canManage || !canDecide(candidate) || all) return null

  const missing = joinTopics([
    ...(personal ? [] : ['personal, tax and bank details']),
    ...(health ? [] : ['health answers']),
    ...(pay ? [] : ['pay rates']),
  ])
  return (
    <Alert tone="info" title="You cannot approve this candidate">
      Approving means checking every detail and confirming the pay rate. You do not have access to {missing}. Ask a colleague with full access to approve.
    </Alert>
  )
}

/**
 * AC-31.26: activating is refused without `sensitive_data.read` (an expired visa would state a withheld value), so the page says
 * so. Only that permission matters here: health and pay do not. Without `candidates.manage` nothing is shown.
 */
export function ActivateBlockedAlert({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const canManage = useCan('candidates.manage')
  const { personal } = useDetailAccess()
  if (!canManage || !canActivate(candidate) || personal) return null

  return (
    <Alert tone="info" title="You cannot activate this candidate">
      Activating checks the visa expiry date. You do not have access to personal, tax and bank details. Ask a colleague with full access to activate.
    </Alert>
  )
}
