import { usePageTitle } from '@/components/layout/use-page-title'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { usePortalCompany } from '@/components/layout/portal-company'
import { PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { PortalApiError, getPortalForm, portalQueryKey, type PortalBlock, type PortalSubmitted } from './portal-api'
import { PortalAgreementView } from './portal-agreement'
import { PortalLocked } from './portal-locked'
import { PortalWizard } from './portal-wizard'
import { PortalBlocked, PortalConfirmation } from './portal-states'

export function PortalPage({ token }: Readonly<{ token: string }>) {
  usePageTitle('Onboarding')
  // A 403 on a step save / submit / upload and a successful submit replace the form without another GET.
  const [blocked, setBlocked] = useState<PortalBlock>()
  const [submitted, setSubmitted] = useState<PortalSubmitted>()
  const query = useQuery({
    queryKey: portalQueryKey(token),
    queryFn: () => getPortalForm(token),
    // A step keeps what the candidate typed: never refetch behind their back (a saved step refetches on purpose).
    refetchOnWindowFocus: false,
  })

  // A failed background refetch (after an upload) must not discard the form: only a blocking error wins over data.
  const block = query.error instanceof PortalApiError ? query.error.block : undefined
  // AC-34.21: a refused link names no company anywhere.
  usePortalCompany(blocked || block ? undefined : query.data?.companyName)
  let content
  if (submitted) {
    // AC-13.8: with review off the agreement is ready at once, so the candidate goes straight to step 2.
    content =
      submitted.status === 'ContractReady' ? (
        <PortalAgreementView token={token} />
      ) : (
        <PortalConfirmation submittedAt={submitted.submittedAt} />
      )
  } else if (blocked) {
    content = <PortalBlocked token={token} block={blocked} onBlock={setBlocked} />
  } else if (block === 'locked') {
    // AC-11.11: a finished candidate sees what they submitted.
    content = <PortalLocked token={token} />
  } else if (block) {
    content = <PortalBlocked token={token} block={block} onBlock={setBlocked} />
  } else if (query.data) {
    content = <PortalWizard token={token} form={query.data} onSubmitted={setSubmitted} onBlocked={setBlocked} />
  } else if (query.isError) {
    content = (
      <PortalFailed
        onRetry={() => void query.refetch()}
        message={query.error instanceof PortalApiError && query.error.status === 429 ? tooManyAttemptsMessage : undefined}
      />
    )
  } else {
    content = <PortalLoading />
  }

  // The frame (header and column) comes from `routes/_portal/route.tsx`.
  return content
}
