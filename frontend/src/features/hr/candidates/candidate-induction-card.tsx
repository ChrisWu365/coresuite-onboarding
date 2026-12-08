import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { DetailField } from '@/features/hr/shared/detail-field'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { downloadHsAcknowledgement, type CandidateDetail } from './candidates-api'

const hash = 'font-mono text-xs break-all'

/** AC-16.14: the evidence of the candidate's H&S declaration and an admin download of the signed acknowledgement. */
export function CandidateInductionCard({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const [downloading, setDownloading] = useState(false)
  const [error, setError] = useState<string>()
  const induction = candidate.induction
  if (!induction) return null

  async function download() {
    setDownloading(true)
    setError(undefined)
    try {
      saveBlob(await downloadHsAcknowledgement(candidate.id), 'H&S acknowledgement (signed).pdf')
    } catch {
      setError('Could not download the H&S acknowledgement. Please try again.')
    } finally {
      setDownloading(false)
    }
  }

  return (
    <section aria-label="H&S induction" className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">H&amp;S induction</h2>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <DetailField label="Signed at (UTC)">{formatDateTime(induction.signedAt)}</DetailField>
        <DetailField label="Signed at (New Zealand)">{induction.signedAtNz}</DetailField>
        <DetailField label="Method">{induction.method}</DetailField>
        <DetailField label="Typed name">{induction.typedName}</DetailField>
        <DetailField label="IP address">{induction.ipAddress}</DetailField>
        <DetailField label="User agent">{induction.userAgent}</DetailField>
        <DetailField label="Acknowledgement PDF SHA-256">
          <span className={hash}>{induction.pdfSha256}</span>
        </DetailField>
      </dl>
      <div>
        <Button type="button" variant="outline" disabled={downloading} onClick={() => void download()}>
          {downloading ? 'Downloading…' : 'Download H&S acknowledgement PDF'}
        </Button>
      </div>
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
    </section>
  )
}
