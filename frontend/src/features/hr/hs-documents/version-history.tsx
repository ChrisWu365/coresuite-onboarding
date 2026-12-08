import { Download } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { formatSize } from '@/features/hr/shared/documents-section'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { HsDocumentDetail } from './hs-documents-api'
import { HsQuizView } from './hs-quiz-view'

/** Every published version, newest first, each with its source format, its quiz and its own PDF download. */
export function VersionHistory({ versions }: Readonly<{ versions: HsDocumentDetail['versions'] }>) {
  const { downloading, error, download } = useDocumentDownload()

  return (
    <section aria-label="Version history" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Version history</h2>
      <table className="w-full text-sm">
        <thead>
          <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
            <th className="py-2 pr-3">Version</th>
            <th className="py-2 pr-3">File</th>
            <th className="py-2 pr-3">Source</th>
            <th className="py-2 pr-3">Quiz</th>
            <th className="py-2 pr-3">Size</th>
            <th className="py-2 pr-3">Published</th>
            <th className="py-2">
              <span className="sr-only">Download</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {versions.map(({ version, document, publishedAt, sourceFormat, quiz }) => (
            <tr key={version} className="border-b border-slate-100 last:border-0">
              <td className="py-2 pr-3">v{version}</td>
              <td className="py-2 pr-3 break-all">{document.originalFileName}</td>
              <td className="py-2 pr-3">
                <span className="rounded-full border border-slate-200 bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-600">
                  {sourceFormat === 'Word' ? 'Word' : 'PDF'}
                </span>
              </td>
              <td className="py-2 pr-3">
                <HsQuizView quiz={quiz} />
              </td>
              <td className="py-2 pr-3">{formatSize(document.sizeBytes)}</td>
              <td className="py-2 pr-3">{formatDateTime(publishedAt)}</td>
              <td className="py-2 text-right">
                <Button
                  variant="outline"
                  size="sm"
                  disabled={downloading === document.id}
                  aria-label={`Download version ${version}`}
                  onClick={() => void download(document)}
                >
                  <Download className="size-4" />
                  {downloading === document.id ? 'Downloading…' : 'Download'}
                </Button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {error && <p role="alert" className="text-sm text-rose-700">{error}</p>}
    </section>
  )
}
