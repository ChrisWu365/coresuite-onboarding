import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { PortalCard, PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { inductionErrorMessage } from './induction-errors'
import { PortalApiError, type PortalBlock } from './portal-api'
import { InductionDocument } from './portal-induction-document'
import { getInduction, inductionQueryKey, signInduction, type Induction } from './portal-induction-api'
import { PortalBlocked } from './portal-states'
import { SignatureForm } from './signature-form'
import { SignedAcknowledgementDownload, SignedAgreementDownload } from './signed-agreement'

export const declarationText =
  "I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules."

/** AC-16.1: step 3 shown where the wizard's steps are shown. */
function InductionHeading() {
  return (
    <>
      <p className="text-sm font-medium text-indigo-600">Step 3</p>
      <h1 className="text-xl font-semibold">Health &amp; Safety induction</h1>
    </>
  )
}

/**
 * Step 3 (AC-16.1 to AC-16.9): every locked H&S document rendered in the page with its quiz, then one declaration with
 * a drawn or typed signature. With no locked documents only the declaration is shown. `emailSent` is false when the
 * signed agreement could not be emailed right after signing (AC-14.9).
 */
export function PortalInduction({ token, emailSent = true }: Readonly<{ token: string; emailSent?: boolean }>) {
  const [moved, setMoved] = useState<PortalBlock>()
  const [signed, setSigned] = useState(false)
  const queryClient = useQueryClient()
  const key = inductionQueryKey(token)
  const query = useQuery({ queryKey: key, queryFn: () => getInduction(token), refetchOnWindowFocus: false })
  const error = query.error instanceof PortalApiError ? query.error : undefined

  // Completed is final on the server, so the page marks it without another request.
  function markCompleted(versionId: string) {
    queryClient.setQueryData<Induction>(key, (current) => {
      if (!current) return current
      const items = current.items.map((item) => (item.versionId === versionId ? { ...item, completed: true } : item))
      return { items, allCompleted: items.every((item) => item.completed) }
    })
  }

  if (signed) {
    return (
      <PortalCard title="Your onboarding is complete">
        <p role="status" className="text-sm text-slate-600">
          Thank you. HR will be in touch about your start. Your signed documents are ready to download.
        </p>
        <SignedAgreementDownload token={token} />
        <SignedAcknowledgementDownload token={token} />
      </PortalCard>
    )
  }
  if (moved) return <PortalBlocked token={token} block={moved} onBlock={setMoved} />
  if (error?.block) return <PortalBlocked token={token} block={error.block} onBlock={setMoved} />
  if (query.isError) {
    return (
      <PortalFailed
        onRetry={() => void query.refetch()}
        message={error?.status === 429 ? tooManyAttemptsMessage : inductionErrorMessage(query.error, 'We could not load your induction. Please try again.')}
      />
    )
  }
  if (!query.data) return <PortalLoading />
  const induction = query.data

  return (
    <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
      <InductionHeading />
      <section aria-label="Your agreement is signed" className="flex flex-col gap-3 rounded-lg border border-emerald-200 bg-emerald-50 p-3 sm:p-4">
        <h2 className="text-base font-semibold">Your agreement is signed</h2>
        <SignedAgreementDownload token={token} emailSent={emailSent} />
      </section>
      <p className="text-sm text-slate-600">
        {induction.items.length === 0
          ? 'No Health and Safety documents were assigned to you. Sign the declaration below to finish.'
          : 'Read each document to the end, then answer its questions. When every document is done, sign the declaration at the bottom of the page.'}
      </p>
      {induction.items.map((item) => (
        <InductionDocument key={item.versionId} token={token} item={item} onCompleted={markCompleted} onBlock={setMoved} />
      ))}
      <section aria-label="Declaration" className="flex flex-col gap-3 border-t border-slate-200 pt-4">
        <h2 className="text-base font-semibold">Declaration</h2>
        {induction.allCompleted ? (
          <SignatureForm
            ariaLabel="Sign the declaration"
            acceptText={declarationText}
            buttonLabel="Sign declaration"
            onBlock={setMoved}
            errorMessage={(caught) => inductionErrorMessage(caught, 'We could not sign your declaration and nothing was saved. Please try again.')}
            submit={async ({ accepted, drawnSignaturePng, typedSignature }) => {
              await signInduction(token, { declarationAccepted: accepted, drawnSignaturePng, typedSignature })
              setSigned(true)
            }}
          />
        ) : (
          <p className="text-sm text-slate-600">Complete every document above to unlock the declaration.</p>
        )}
      </section>
    </section>
  )
}
