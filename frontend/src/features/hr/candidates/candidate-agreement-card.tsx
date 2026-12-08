import { Button } from '@/components/ui/button'
import { DetailField } from '@/features/hr/shared/detail-field'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { CandidateDetail } from './candidates-api'

type LockedHs = CandidateDetail['hsDocuments'][number]

/** AC-16.14: where the candidate is with one locked H&S version. */
export function hsOutcome(document: LockedHs): string {
  if (!document.completedAt) return 'Not completed'
  const at = formatDateTime(document.completedAt)
  if (document.completion === 'QuizPassed') {
    const attempts = Number(document.quizAttempts)
    return `Quiz passed ${at}, ${attempts} ${attempts === 1 ? 'attempt' : 'attempts'}`
  }
  return `Read confirmed ${at}`
}

/** AC-13.19: the template and H&S versions the invite locked, and the generated agreement with an admin download. */
export function CandidateAgreementCard({ candidate: c }: Readonly<{ candidate: CandidateDetail }>) {
  const { downloading, error, download } = useDocumentDownload()
  const agreement = c.agreement

  return (
    <section aria-label="Agreement" className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Agreement</h2>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <DetailField label="Contract template">
          {c.contractTemplate ? `${c.contractTemplate.title}, version ${Number(c.contractTemplate.version)}` : null}
        </DetailField>
        <DetailField label="H&S documents">
          {c.hsDocuments.length === 0 ? (
            'None locked'
          ) : (
            <ul>
              {c.hsDocuments.map((document) => (
                <li key={document.hsDocumentId}>
                  {`${document.title}, version ${Number(document.version)}`}
                  <span className="block text-xs text-slate-500">{hsOutcome(document)}</span>
                </li>
              ))}
            </ul>
          )}
        </DetailField>
        <DetailField label="Generated agreement">
          {agreement ? `${agreement.title}, ${agreement.status}, generated ${formatDateTime(agreement.generatedAt)}` : 'Not generated yet'}
        </DetailField>
      </dl>
      {agreement && (
        <div>
          <Button type="button" variant="outline" disabled={downloading !== undefined} onClick={() => void download(agreement.document)}>
            {downloading ? 'Downloading…' : 'Download agreement PDF'}
          </Button>
        </div>
      )}
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
    </section>
  )
}
