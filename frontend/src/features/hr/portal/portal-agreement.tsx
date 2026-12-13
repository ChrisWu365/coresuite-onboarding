import { useQuery } from '@tanstack/react-query'
import { useCallback, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalCard, PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { AgreementViewer } from './agreement-viewer'
import { downloadPortalAgreement, getPortalAgreement, PortalApiError, type PortalBlock, type SignResult } from './portal-api'
import { PortalInduction } from './portal-induction'
import { PortalBlocked } from './portal-states'
import { SignForm } from './sign-form'
import { SummaryRows } from './summary-rows'

const draftFileName = 'Employment agreement (unsigned draft).pdf'

/** Step 2 (AC-13.17, AC-14.1): the agreement rendered in the page, its unsigned draft as a PDF, and the signature. */
export function PortalAgreementView({ token }: Readonly<{ token: string }>) {
  const [moved, setMoved] = useState<PortalBlock>()
  const [signed, setSigned] = useState<SignResult>()
  // The viewer's download, reused for the draft button; without it (viewer failed or still loading) the button fetches.
  const draft = useRef<Blob>(undefined)
  const rememberDraft = useCallback((blob: Blob) => {
    draft.current = blob
  }, [])
  const [downloading, setDownloading] = useState(false)
  const [downloadError, setDownloadError] = useState<string>()
  const query = useQuery({
    queryKey: ['portal', token, 'agreement'],
    queryFn: () => getPortalAgreement(token),
    refetchOnWindowFocus: false,
  })
  const error = query.error instanceof PortalApiError ? query.error : undefined

  async function download() {
    setDownloading(true)
    setDownloadError(undefined)
    try {
      saveBlob(draft.current ?? (await downloadPortalAgreement(token)), draftFileName)
    } catch (caught) {
      // The link expired or the agreement is gone meanwhile: the page changes instead of showing an error.
      if (caught instanceof PortalApiError && caught.block) setMoved(caught.block)
      else setDownloadError('Could not download the draft. Please try again.')
    } finally {
      setDownloading(false)
    }
  }

  // AC-14.9 / AC-16.1: straight after signing the candidate continues at step 3, without another request for the agreement.
  if (signed) return <PortalInduction token={token} emailSent={signed.emailSent} />
  if (moved) return <PortalBlocked token={token} block={moved} onBlock={setMoved} />
  if (error?.block) return <PortalBlocked token={token} block={error.block} onBlock={setMoved} />
  if (query.isError) {
    return (
      <PortalFailed
        onRetry={() => void query.refetch()}
        message={error?.status === 429 ? tooManyAttemptsMessage : 'We could not load your agreement. Please try again.'}
      />
    )
  }
  if (!query.data) return <PortalLoading />
  const agreement = query.data

  return (
    <>
      <PortalCard title="Your employment agreement">
        <p className="text-sm text-body">Your details are complete. Read the agreement below, then sign it at the bottom of the page.</p>
        <SummaryRows
          rows={[
            { label: 'Agreement', value: agreement.title },
            { label: 'Job role', value: agreement.jobRole },
            { label: 'Pay rate', value: `$${Number(agreement.payRate).toFixed(2)} per hour` },
            { label: 'Start date', value: formatDate(agreement.startDate) },
            { label: 'Generated', value: formatDateTime(agreement.generatedAt) },
          ]}
        />
        {downloadError && (
          <p role="alert" className="text-sm text-danger">
            {downloadError}
          </p>
        )}
        <AgreementViewer token={token} onBlock={setMoved} onLoaded={rememberDraft} />
        <Button type="button" size="lg" variant="secondary" className="w-full" disabled={downloading} onClick={() => void download()}>
          {downloading ? 'Downloading…' : 'Download unsigned draft'}
        </Button>
      </PortalCard>
      <PortalCard title="Sign the agreement" level={2}>
        <SignForm token={token} onSigned={setSigned} onBlock={setMoved} />
      </PortalCard>
    </>
  )
}
