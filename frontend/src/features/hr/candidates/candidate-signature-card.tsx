import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { CandidateDetail } from './candidates-api'

const hash = 'font-mono text-xs break-all'

/** AC-14.10: the audit trail of the candidate's electronic signature and an admin download of the sealed PDF. */
export function CandidateSignatureCard({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { downloading, error, download } = useDocumentDownload()
  const signature = candidate.signature
  if (!signature) return null

  return (
    <Card aria-label="Signature">
      <CardHeader title="Signature" />
      <CardContent className="flex flex-col gap-4">
        <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Field label="Signed at (UTC)">{formatDateTime(signature.signedAt)}</Field>
          <Field label="Signed at (New Zealand)">{signature.signedAtNz}</Field>
          <Field label="Method">{signature.method}</Field>
          <Field label="Typed name">{signature.typedName}</Field>
          <Field label="IP address">{signature.ipAddress}</Field>
          <Field label="User agent">{signature.userAgent}</Field>
          <Field label="Unsigned PDF SHA-256">
            <span className={hash}>{signature.unsignedSha256}</span>
          </Field>
          <Field label="Signed PDF SHA-256">
            <span className={hash}>{signature.signedSha256}</span>
          </Field>
        </dl>
        <div>
          <Button
            type="button"
            variant="secondary"
            disabled={downloading !== undefined}
            onClick={() => void download({ id: signature.signedDocumentId, originalFileName: 'Employment agreement (signed).pdf' })}
          >
            {downloading ? 'Downloading…' : 'Download signed agreement PDF'}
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
