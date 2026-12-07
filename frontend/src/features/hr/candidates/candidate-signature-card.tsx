import { Button } from '@/components/ui/button'
import { DetailField } from '@/features/hr/shared/detail-field'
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
    <section aria-label="Signature" className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Signature</h2>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <DetailField label="Signed at (UTC)">{formatDateTime(signature.signedAt)}</DetailField>
        <DetailField label="Signed at (New Zealand)">{signature.signedAtNz}</DetailField>
        <DetailField label="Method">{signature.method}</DetailField>
        <DetailField label="Typed name">{signature.typedName}</DetailField>
        <DetailField label="IP address">{signature.ipAddress}</DetailField>
        <DetailField label="User agent">{signature.userAgent}</DetailField>
        <DetailField label="Unsigned PDF SHA-256">
          <span className={hash}>{signature.unsignedSha256}</span>
        </DetailField>
        <DetailField label="Signed PDF SHA-256">
          <span className={hash}>{signature.signedSha256}</span>
        </DetailField>
      </dl>
      <div>
        <Button
          type="button"
          variant="outline"
          disabled={downloading !== undefined}
          onClick={() => void download({ id: signature.signedDocumentId, originalFileName: 'Employment agreement (signed).pdf' })}
        >
          {downloading ? 'Downloading…' : 'Download signed agreement PDF'}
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
