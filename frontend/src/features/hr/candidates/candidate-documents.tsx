import { DocumentsSection } from '@/features/hr/shared/documents-section'
import { DocumentUploadForm } from '@/features/hr/shared/document-upload-form'
import { documentTypes } from '@/features/hr/shared/document-types'
import { canUpload } from './candidate-rules'
import { uploadDocument, type CandidateDetail } from './candidates-api'

export function CandidateDocuments({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  return (
    <DocumentsSection documents={candidate.documents}>
      {canUpload(candidate) && (
        <DocumentUploadForm types={documentTypes} upload={(typeId, file) => uploadDocument(candidate.id, typeId, file)} />
      )}
    </DocumentsSection>
  )
}
