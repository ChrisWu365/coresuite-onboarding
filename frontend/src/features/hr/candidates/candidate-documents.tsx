import { useCan } from '@/components/layout/use-can'
import { DocumentsSection } from '@/features/hr/shared/documents-section'
import { DocumentUploadForm } from '@/features/hr/shared/document-upload-form'
import { documentTypes } from '@/features/hr/shared/document-types'
import { canUpload } from './candidate-rules'
import { uploadDocument, type CandidateDetail } from './candidates-api'

export function CandidateDocuments({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  // The form decides what to show without the permission: a refused upload's message must outlive the button (AC-31.21).
  const canManage = useCan('candidates.manage')
  return (
    <DocumentsSection documents={candidate.documents}>
      {canUpload(candidate) && (
        <DocumentUploadForm askOnLeave permitted={canManage} types={documentTypes} upload={(typeId, file) => uploadDocument(candidate.id, typeId, file)} />
      )}
    </DocumentsSection>
  )
}
