import { Download } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/sites/format-date-time'
import { canUpload } from './candidate-rules'
import { downloadDocument, uploadDocument, type CandidateDetail, type CandidateDocument } from './candidates-api'
import { DocumentUploadForm } from './document-upload-form'
import { documentTypeLabel, documentTypes } from './document-types'
import { saveBlob } from './save-blob'

export function formatSize(bytes: number | string): string {
  const size = Number(bytes)
  if (size < 1024) return `${size} B`
  if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`
  return `${(size / (1024 * 1024)).toFixed(1)} MB`
}

type SectionProps = Readonly<{ documents: CandidateDocument[]; children?: ReactNode }>

/** The documents table with downloads; `children` is the upload form, when the record accepts one. */
export function DocumentsSection({ documents, children }: SectionProps) {
  const [downloading, setDownloading] = useState<string>()
  const [error, setError] = useState<string>()

  async function download(document: CandidateDocument) {
    setDownloading(document.id)
    setError(undefined)
    try {
      saveBlob(await downloadDocument(document.id), document.originalFileName)
    } catch {
      setError(`Could not download ${document.originalFileName}. Please try again.`)
    } finally {
      setDownloading(undefined)
    }
  }

  return (
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Documents</h2>
      {documents.length === 0 ? (
        <p className="text-sm text-slate-600">No documents uploaded.</p>
      ) : (
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
              <th className="py-2 pr-3">Type</th>
              <th className="py-2 pr-3">File</th>
              <th className="py-2 pr-3">Size</th>
              <th className="py-2 pr-3">Uploaded</th>
              <th className="py-2">
                <span className="sr-only">Download</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {documents.map((document) => (
              <tr key={document.id} className="border-b border-slate-100 last:border-0">
                <td className="py-2 pr-3">{documentTypeLabel(document.documentTypeId)}</td>
                <td className="py-2 pr-3 break-all">{document.originalFileName}</td>
                <td className="py-2 pr-3">{formatSize(document.sizeBytes)}</td>
                <td className="py-2 pr-3">{formatDateTime(document.updatedAt)}</td>
                <td className="py-2 text-right">
                  <Button
                    variant="outline"
                    size="sm"
                    disabled={downloading === document.id}
                    aria-label={`Download ${document.originalFileName}`}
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
      )}
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      {children}
    </section>
  )
}

export function CandidateDocuments({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <DocumentsSection documents={candidate.documents}>
      {canUpload(candidate) && (
        <DocumentUploadForm types={documentTypes} upload={(typeId, file) => uploadDocument(candidate.id, typeId, file)} />
      )}
    </DocumentsSection>
  )
}
