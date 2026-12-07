import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { DetailField } from '@/features/hr/shared/detail-field'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalCard, PortalFailed, PortalLoading } from '@/features/hr/shared/portal-states'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { tooManyAttemptsMessage } from '@/features/hr/shared/too-many-attempts'
import { downloadPortalAgreement, getPortalAgreement, PortalApiError, type PortalBlock } from './portal-api'
import { PortalBlocked } from './portal-states'

const draftFileName = 'Employment agreement (unsigned draft).pdf'

/** Step 2 (AC-13.17, view only): the terms of the generated agreement and its unsigned draft as a PDF. */
export function PortalAgreementView({ token }: Readonly<{ token: string }>) {
  const [moved, setMoved] = useState<PortalBlock>()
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
      saveBlob(await downloadPortalAgreement(token), draftFileName)
    } catch (caught) {
      // The link expired or the agreement is gone meanwhile: the page changes instead of showing an error.
      if (caught instanceof PortalApiError && caught.block) setMoved(caught.block)
      else setDownloadError('Could not download the draft. Please try again.')
    } finally {
      setDownloading(false)
    }
  }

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
    <PortalCard title="Your employment agreement">
      <p className="text-sm text-slate-600">
        Your details are complete. Read the agreement below. Signing opens in a later step, so there is nothing to sign yet.
      </p>
      <dl className="grid gap-4 sm:grid-cols-2">
        <DetailField label="Agreement">{agreement.title}</DetailField>
        <DetailField label="Job role">{agreement.jobRole}</DetailField>
        <DetailField label="Pay rate">{`$${Number(agreement.payRate).toFixed(2)} per hour`}</DetailField>
        <DetailField label="Start date">{formatDate(agreement.startDate)}</DetailField>
        <DetailField label="Generated">{formatDateTime(agreement.generatedAt)}</DetailField>
      </dl>
      {downloadError && (
        <p role="alert" className="text-sm text-rose-700">
          {downloadError}
        </p>
      )}
      <div>
        <Button type="button" disabled={downloading} onClick={() => void download()}>
          {downloading ? 'Downloading…' : 'Download unsigned draft'}
        </Button>
      </div>
    </PortalCard>
  )
}
