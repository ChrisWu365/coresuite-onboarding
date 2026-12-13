import { useState } from 'react'
import { Button } from '@/components/ui/button'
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

/** The candidate's own documents (metadata only: the portal has no download); "Add a document" reveals the upload form. */
export function PortalDocuments({ token, documents, onUploaded, onBlocked }: Props) {
  const [adding, setAdding] = useState(false)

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
    <section aria-label="Documents" className="flex flex-col gap-3">
      <h3 className="text-sm font-semibold text-foreground">Documents</h3>
      <p className="text-sm text-body">Your proof of right to work is listed here. You can add other documents, such as qualifications, or leave this empty.</p>
      {documents.length === 0 ? (
        <p className="text-sm text-muted-foreground">No documents uploaded.</p>
      ) : (
        <ul className="flex flex-col">
          {documents.map((document) => (
            <li key={document.id} className="flex flex-col gap-0.5 border-t border-divider py-2 first:border-t-0 first:pt-0">
              <span className="font-medium break-all text-foreground">{document.originalFileName}</span>
              <span className="text-xs text-muted-foreground">
                {documentTypeLabel(document.documentTypeId)} · {formatSize(document.sizeBytes)} · uploaded {formatDateTime(document.updatedAt)}
              </span>
            </li>
          ))}
        </ul>
      )}
      {adding ? (
        <DocumentUploadForm types={candidateDocumentTypes} upload={upload} />
      ) : (
        <Button type="button" size="lg" variant="secondary" className="w-full" onClick={() => setAdding(true)}>
          Add a document
        </Button>
      )}
    </section>
  )
}
