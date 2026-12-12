import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/features/hr/shared/load-error'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { listHsDocuments, type HsDocument } from './hs-documents-api'
import { HsActiveBadge } from './hs-active-badge'
import { UploadHsDocumentDialog } from './upload-hs-document-dialog'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function HsDocumentsPage() {
  const [uploading, setUploading] = useState(false)
  const documents = useQuery({ queryKey: hsDocumentsQueryKey, queryFn: listHsDocuments })

  return (
    <div className="flex flex-col gap-6">
      <HeaderAction>
        <Button onClick={() => setUploading(true)}>
          <Plus className="size-4" />
          Upload H&amp;S document
        </Button>
      </HeaderAction>

      <h1 className="text-lg font-semibold">H&amp;S documents</h1>

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        {documents.isPending && <p className={messageClass}>Loading H&amp;S documents…</p>}
        {documents.isError && (
          <LoadError message="Could not load the H&S documents." onRetry={() => void documents.refetch()} />
        )}
        {documents.data?.length === 0 && (
          <div className="flex flex-col items-center gap-3 p-12 text-center">
            <ShieldCheck className="size-5 text-slate-400" />
            <p className="text-sm font-medium">No H&amp;S documents yet.</p>
            <Button onClick={() => setUploading(true)}>
              <Plus className="size-4" />
              Upload the first one
            </Button>
            <SampleDownload kind="hs-document" />
          </div>
        )}
        {!!documents.data?.length && <DocumentsTable documents={documents.data} />}
      </section>

      {uploading && <UploadHsDocumentDialog onClose={() => setUploading(false)} />}
    </div>
  )
}

function DocumentsTable({ documents }: Readonly<{ documents: HsDocument[] }>) {
  return (
    <table className="w-full text-sm">
      <thead>
        <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
          <th className="px-4 py-2">Title</th>
          <th className="px-4 py-2">Current version</th>
          <th className="px-4 py-2">Mandatory</th>
          <th className="px-4 py-2">Status</th>
          <th className="px-4 py-2">Pending</th>
          <th className="px-4 py-2">Acknowledged</th>
        </tr>
      </thead>
      <tbody>
        {documents.map((document) => (
          <tr key={document.id} className="border-b border-slate-100 last:border-0">
            <td className="px-4 py-2">
              <Link to="/hs-documents/$hsDocumentId" params={{ hsDocumentId: document.id }} className="text-indigo-600">
                {document.title}
              </Link>
            </td>
            <td className="px-4 py-2">v{document.currentVersion}</td>
            <td className="px-4 py-2">{document.isMandatory ? 'Yes' : 'No'}</td>
            <td className="px-4 py-2">
              <HsActiveBadge isActive={document.isActive} />
            </td>
            <td className="px-4 py-2">{document.pendingCount}</td>
            <td className="px-4 py-2">{document.acknowledgedCount}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
