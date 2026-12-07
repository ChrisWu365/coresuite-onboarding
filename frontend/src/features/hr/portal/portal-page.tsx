import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { PortalApiError, getPortalForm, portalQueryKey, type PortalBlock, type PortalSubmitted } from './portal-api'
import { PortalAgreementView } from './portal-agreement'
import { PortalLocked } from './portal-locked'
import { PortalWizard } from './portal-wizard'
import { PortalBlocked, PortalConfirmation } from './portal-states'

export function PortalPage({ token }: Readonly<{ token: string }>) {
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
    const form = query.data
    content = (
      <>
        <section className="flex flex-col gap-2 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
          <h1 className="text-xl font-semibold">Complete your details</h1>
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
            <dt className="text-slate-500">Preferred name</dt>
            <dd>{form.fullName}</dd>
            <dt className="text-slate-500">Job role</dt>
            <dd>{form.positionTitle}</dd>
          </dl>
          <p className="text-xs text-slate-500">This link expires {formatDateTime(form.tokenExpiresAt)}.</p>
        </section>
        {form.reviewNote && (
          <div role="note" className="rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
            <strong className="font-semibold">HR asked for changes:</strong> {form.reviewNote}
          </div>
        )}
        <PortalWizard token={token} form={form} onSubmitted={setSubmitted} onBlocked={setBlocked} />
      </>
    )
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

  return <main className="mx-auto flex max-w-2xl flex-col gap-4 p-4 sm:gap-6 sm:p-6">{content}</main>
}
