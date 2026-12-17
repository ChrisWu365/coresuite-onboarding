import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { NoAccessLabel, useCanDownload } from '@/features/hr/shared/file-access'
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
  const canDownload = useCanDownload('agreement')

  return (
    <Card aria-label="Agreement">
      <CardHeader title="Agreement" />
      <CardContent className="flex flex-col gap-3 py-2">
        <dl>
          <Field layout="inline" label="Contract template">
            {c.contractTemplate ? `${c.contractTemplate.title}, version ${Number(c.contractTemplate.version)}` : null}
          </Field>
          <Field layout="inline" label="H&S documents">
            {c.hsDocuments.length === 0 ? (
              'None locked'
            ) : (
              <ul>
                {c.hsDocuments.map((document) => (
                  <li key={document.hsDocumentId}>
                    {`${document.title}, version ${Number(document.version)}`}
                    <span className="block text-xs text-muted-foreground">{hsOutcome(document)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Field>
          <Field layout="inline" label="Generated agreement">
            {agreement ? `${agreement.title}, ${agreement.status}, generated ${formatDateTime(agreement.generatedAt)}` : 'Not generated yet'}
          </Field>
        </dl>
        {agreement && (
          <div className="pb-2">
            {canDownload ? (
              <Button type="button" variant="secondary" size="sm" disabled={downloading !== undefined} onClick={() => void download(agreement.document)}>
                {downloading ? 'Downloading…' : 'Download agreement PDF'}
              </Button>
            ) : (
              <NoAccessLabel />
            )}
          </div>
        )}
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
      </CardContent>
    </Card>
  )
}
