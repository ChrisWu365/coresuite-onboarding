import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { NoAccessLabel, useCanDownload } from '@/features/hr/shared/file-access'
import { isWithheld } from '@/features/hr/shared/withheld'
import { RevealToggle, useReveal } from '@/features/hr/shared/reveal-toggle'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { CandidateDetail } from './candidates-api'
import { SignerEvidenceFields } from './signer-evidence-fields'

const hash = 'font-mono text-xs break-all'

/** AC-14.10: the audit trail of the candidate's electronic signature and an admin download of the sealed PDF. AC-28.2: IP address and user agent are partly masked until Show. */
export function CandidateSignatureCard({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { downloading, error, download } = useDocumentDownload()
  const reveal = useReveal()
  const canDownload = useCanDownload('agreement')
  const signature = candidate.signature
  if (!signature) return null

  return (
    <Card aria-label="Signature">
      <CardHeader title="Signature" actions={<RevealToggle what="signature details" shown={reveal.shown} onToggle={reveal.toggle} />} />
      <CardContent className="flex flex-col gap-4">
        <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <SignerEvidenceFields evidence={signature} shown={reveal.shown} ipWithheld={isWithheld(candidate.withheld, 'Personal')} />
          <Field label="Unsigned PDF SHA-256">
            <span className={hash}>{signature.unsignedSha256}</span>
          </Field>
          <Field label="Signed PDF SHA-256">
            <span className={hash}>{signature.signedSha256}</span>
          </Field>
        </dl>
        <div>
          {canDownload ? (
            <Button
              type="button"
              variant="secondary"
              disabled={downloading !== undefined}
              onClick={() => void download({ id: signature.signedDocumentId, originalFileName: 'Employment agreement (signed).pdf' })}
            >
              {downloading ? 'Downloading…' : 'Download signed agreement PDF'}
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
