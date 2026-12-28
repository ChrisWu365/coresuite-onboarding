import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useState } from 'react'
import { PortalCard, PortalFailed, PortalLoading, PortalState } from '@/features/hr/shared/portal-states'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { inductionErrorMessage } from './induction-errors'
import { PortalApiError, type PortalBlock } from './portal-api'
import { InductionDocument } from './portal-induction-document'
import { getInduction, inductionQueryKey, signInduction, type Induction } from './portal-induction-api'
import { PortalBlocked } from './portal-states'
import { SignatureForm } from './signature-form'
import { SignedAcknowledgementDownload, SignedAgreementDownload } from './signed-agreement'
import { SuccessBanner } from './success-banner'

export const declarationText =
  "I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules."

/** AC-48.23: with no locked documents the candidate declares nothing about reading any. The PDF carries the same sentence. */
export const noDocumentsDeclarationText =
  "No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules."

/** AC-16.1 / AC-25.9: step 3 shown where the wizard's steps are shown, as the page heading outside a card. */
function InductionHeading() {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-[13px] font-semibold text-muted-foreground">Step 3</p>
      <h1 className="text-title tracking-[-0.01em] text-foreground">Health &amp; Safety induction</h1>
    </div>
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

  // AC-37.7: a block found after signing (a download) replaces the success page too.
  if (moved) return <PortalBlocked token={token} block={moved} onBlock={setMoved} />
  if (signed) {
    return (
      <PortalState
        tone="success"
        title="Your onboarding is complete"
        action={
          <>
            <SignedAgreementDownload token={token} onBlock={setMoved} />
            <SignedAcknowledgementDownload token={token} onBlock={setMoved} />
          </>
        }
      >
        <p role="status" className="text-sm text-body">
          Thank you. HR will be in touch about your start. Your signed documents are ready to download.
        </p>
      </PortalState>
    )
  }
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
    <>
      <InductionHeading />
      <SuccessBanner title="Your agreement is signed">
        <SignedAgreementDownload token={token} emailSent={emailSent} onBlock={setMoved} />
      </SuccessBanner>
      <p className="text-sm text-body">
        {induction.items.length === 0
          ? 'No Health and Safety documents were assigned to you. Sign the declaration below to finish.'
          : 'Read each document to the end, then answer its questions. When every document is done, sign the declaration at the bottom of the page.'}
      </p>
      {induction.items.map((item) => (
        <InductionDocument key={item.versionId} token={token} item={item} onCompleted={markCompleted} onBlock={setMoved} />
      ))}
      <PortalCard title="Declaration" level={2} ariaLabel="Declaration">
        {induction.allCompleted ? (
          <SignatureForm
            ariaLabel="Sign the declaration"
            acceptText={induction.items.length === 0 ? noDocumentsDeclarationText : declarationText}
            buttonLabel="Sign declaration"
            onBlock={setMoved}
            errorMessage={(caught) => inductionErrorMessage(caught, 'We could not sign your declaration and nothing was saved. Please try again.')}
            submit={async ({ accepted, drawnSignaturePng, typedSignature }) => {
              await signInduction(token, { declarationAccepted: accepted, drawnSignaturePng, typedSignature })
              setSigned(true)
            }}
          />
        ) : (
          <p className="flex items-center gap-2.5 rounded-card bg-divider p-3.5 text-sm text-body">
            <Lock aria-hidden="true" className="size-[18px] shrink-0" />
            Complete every document above to unlock the declaration.
          </p>
        )}
      </PortalCard>
    </>
  )
}
