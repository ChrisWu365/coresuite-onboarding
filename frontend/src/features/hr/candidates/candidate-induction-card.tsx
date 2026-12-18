import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { failureMessage } from '@/api/api-field-error'
import { sensitiveViewsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { NoAccessLabel, useCanDownload } from '@/features/hr/shared/file-access'
import { isWithheld } from '@/features/hr/shared/withheld'
import { RevealToggle, ShowFailure } from '@/features/hr/shared/reveal-toggle'
import { useShown } from '@/features/hr/shared/use-shown'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { downloadHsAcknowledgement, type CandidateDetail } from './candidates-api'
import { showCandidatePersonal } from './candidate-show-api'
import { SignerEvidenceFields } from './signer-evidence-fields'

const hash = 'font-mono text-xs break-all'

/** AC-16.14: the evidence of the candidate's H&S declaration and an admin download of the signed acknowledgement. AC-41.2: IP address and user agent are partly masked until Show. */
export function CandidateInductionCard({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const [downloading, setDownloading] = useState(false)
  const [error, setError] = useState<string>()
  const shown = useShown(async () => (await showCandidatePersonal(candidate.id, 'HsInduction')).hsInduction)
  const queryClient = useQueryClient()
  const canDownload = useCanDownload('personal')
  const induction = candidate.induction
  const personalWithheld = isWithheld(candidate.withheld, 'Personal')
  if (!induction) return null

  async function download() {
    setDownloading(true)
    setError(undefined)
    try {
      saveBlob(await downloadHsAcknowledgement(candidate.id), 'H&S acknowledgement (signed).pdf')
      void queryClient.invalidateQueries({ queryKey: sensitiveViewsQueryKey })
    } catch (failure) {
      setError(failureMessage(failure, 'Could not download the H&S acknowledgement. Please try again.'))
    } finally {
      setDownloading(false)
    }
  }

  return (
    <Card aria-label="H&S induction">
      <CardHeader title="H&S induction" actions={!personalWithheld && <RevealToggle what="H&S induction details" shown={shown} />} />
      <CardContent className="flex flex-col gap-4">
        <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <SignerEvidenceFields evidence={induction} values={shown.values} ipWithheld={personalWithheld} />
          <Field label="Acknowledgement PDF SHA-256">
            <span className={hash}>{induction.pdfSha256}</span>
          </Field>
        </dl>
        <ShowFailure shown={shown} />
        <div>
          {canDownload ? (
            <Button type="button" variant="secondary" disabled={downloading} onClick={() => void download()}>
              {downloading ? 'Downloading…' : 'Download H&S acknowledgement PDF'}
            </Button>
          ) : (
            <NoAccessLabel />
          )}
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
