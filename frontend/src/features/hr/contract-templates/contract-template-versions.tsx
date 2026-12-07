import { Download } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { ContractTemplateDetail } from './contract-templates-api'

/** Every published version, newest first, each with its original `.docx` download. */
export function ContractTemplateVersions({ versions }: Readonly<{ versions: ContractTemplateDetail['versions'] }>) {
  const { downloading, error, download } = useDocumentDownload()

  return (
    <section aria-label="Version history" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Version history</h2>
      <table className="w-full text-sm">
        <thead>
          <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
            <th className="py-2 pr-3">Version</th>
            <th className="py-2 pr-3">File</th>
            <th className="py-2 pr-3">Published</th>
            <th className="py-2 pr-3">Published by</th>
            <th className="py-2">
              <span className="sr-only">Download</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {versions.map(({ version, fileName, documentId, publishedAt, publishedBy, isLatest }) => (
            <tr key={version} className="border-b border-slate-100 last:border-0">
              <td className="py-2 pr-3">
                v{version}
                {isLatest && (
                  <span className="ml-2 rounded-full border border-indigo-200 bg-indigo-50 px-2 py-0.5 text-xs font-medium text-indigo-700">
                    Latest
                  </span>
                )}
              </td>
              <td className="py-2 pr-3 break-all">{fileName}</td>
              <td className="py-2 pr-3">{formatDateTime(publishedAt)}</td>
              <td className="py-2 pr-3 break-all">{publishedBy}</td>
              <td className="py-2 text-right">
                <Button
                  variant="outline"
                  size="sm"
                  disabled={downloading === documentId}
                  aria-label={`Download version ${version}`}
                  onClick={() => void download({ id: documentId, originalFileName: fileName })}
                >
                  <Download className="size-4" />
                  {downloading === documentId ? 'Downloading…' : 'Download'}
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
