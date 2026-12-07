import { formatSize } from '@/features/hr/shared/documents-section'
import { candidateDocumentTypes, documentTypeLabel } from '@/features/hr/shared/document-types'
import { DocumentUploadForm } from '@/features/hr/shared/document-upload-form'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalApiError, uploadPortalDocument, type PortalBlock, type PortalDocument } from './portal-api'

type Props = Readonly<{
  token: string
  documents: PortalDocument[]
  onUploaded: () => void
  onBlocked: (block: PortalBlock) => void
}>

/** The candidate's own documents (metadata only: the portal has no download) and the upload form. */
export function PortalDocuments({ token, documents, onUploaded, onBlocked }: Props) {
  async function upload(typeId: number, file: File) {
    try {
      const saved = await uploadPortalDocument(token, typeId, file)
      onUploaded()
      return saved
    } catch (error) {
      // The link became unusable meanwhile (expired, or the details were submitted elsewhere).
      if (error instanceof PortalApiError && error.block) onBlocked(error.block)
      throw error
    }
  }

  return (
    <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
      <h2 className="text-base font-semibold">Documents</h2>
      <p className="text-sm text-slate-600">Your proof of right to work is listed here. You can add other documents, such as qualifications, or leave this empty.</p>
      {documents.length === 0 ? (
        <p className="text-sm text-slate-600">No documents uploaded.</p>
      ) : (
        <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
              <th className="py-2 pr-3">Type</th>
              <th className="py-2 pr-3">File</th>
              <th className="py-2 pr-3">Size</th>
              <th className="py-2">Uploaded</th>
            </tr>
          </thead>
          <tbody>
            {documents.map((document) => (
              <tr key={document.id} className="border-b border-slate-100 last:border-0">
                <td className="py-2 pr-3">{documentTypeLabel(document.documentTypeId)}</td>
                <td className="py-2 pr-3 break-all">{document.originalFileName}</td>
                <td className="py-2 pr-3">{formatSize(document.sizeBytes)}</td>
                <td className="py-2">{formatDateTime(document.updatedAt)}</td>
              </tr>
            ))}
          </tbody>
        </table>
        </div>
      )}
      <DocumentUploadForm types={candidateDocumentTypes} upload={upload} />
    </section>
  )
}
