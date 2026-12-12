import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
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
    <Card aria-label="H&S induction">
      <CardHeader title="H&S induction" />
      <CardContent className="flex flex-col gap-4">
        <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Field label="Signed at (UTC)">{formatDateTime(induction.signedAt)}</Field>
          <Field label="Signed at (New Zealand)">{induction.signedAtNz}</Field>
          <Field label="Method">{induction.method}</Field>
          <Field label="Typed name">{induction.typedName}</Field>
          <Field label="IP address">{induction.ipAddress}</Field>
          <Field label="User agent">{induction.userAgent}</Field>
          <Field label="Acknowledgement PDF SHA-256">
            <span className={hash}>{induction.pdfSha256}</span>
          </Field>
        </dl>
        <div>
          <Button type="button" variant="secondary" disabled={downloading} onClick={() => void download()}>
            {downloading ? 'Downloading…' : 'Download H&S acknowledgement PDF'}
          </Button>
        </div>
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
      </CardContent>
    </Card>
  )
}
