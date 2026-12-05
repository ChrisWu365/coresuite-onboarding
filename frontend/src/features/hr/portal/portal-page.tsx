import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { PortalApiError, getPortalForm, portalQueryKey, type PortalBlock, type PortalSubmitted } from './portal-api'
import { PortalDocuments } from './portal-documents'
import { PortalForm } from './portal-form'
import { PortalBlocked, PortalConfirmation } from './portal-states'

export function PortalPage({ token }: Readonly<{ token: string }>) {
  const queryClient = useQueryClient()
  // A 403 on submit / upload and a successful submit replace the form without another GET.
  const [blocked, setBlocked] = useState<PortalBlock>()
  const [submitted, setSubmitted] = useState<PortalSubmitted>()
  const query = useQuery({
    queryKey: portalQueryKey(token),
    queryFn: () => getPortalForm(token),
    // The form keeps what the candidate typed: never refetch behind their back.
    refetchOnWindowFocus: false,
  })

  // A failed background refetch (after an upload) must not discard the form: only a blocking error wins over data.
  const block = query.error instanceof PortalApiError ? query.error.block : undefined
  let content
  if (submitted) {
    content = <PortalConfirmation submittedAt={submitted.submittedAt} />
  } else if (blocked) {
    content = <PortalBlocked block={blocked} />
  } else if (block) {
    content = <PortalBlocked block={block} />
  } else if (query.data) {
    const form = query.data
    content = (
      <>
        <section className="flex flex-col gap-2 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
          <h1 className="text-xl font-semibold">Complete your details</h1>
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
            <dt className="text-slate-500">Name</dt>
            <dd>{form.fullName}</dd>
            <dt className="text-slate-500">Position</dt>
            <dd>{form.positionTitle}</dd>
          </dl>
          <p className="text-xs text-slate-500">This link expires {formatDateTime(form.tokenExpiresAt)}.</p>
        </section>
        {form.reviewNote && (
          <div role="note" className="rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
            <strong className="font-semibold">HR asked for changes:</strong> {form.reviewNote}
          </div>
        )}
        <PortalForm token={token} initial={form} onSubmitted={setSubmitted} onBlocked={setBlocked} />
        <PortalDocuments
          token={token}
          documents={form.documents}
          onUploaded={() => void queryClient.invalidateQueries({ queryKey: portalQueryKey(token) })}
          onBlocked={setBlocked}
        />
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

  return <main className="mx-auto flex max-w-2xl flex-col gap-6 p-6">{content}</main>
}
