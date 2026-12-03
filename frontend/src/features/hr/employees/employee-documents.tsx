import { DocumentsSection } from '@/features/hr/candidates/candidate-documents'
import { DocumentUploadForm } from '@/features/hr/candidates/document-upload-form'
import { employeeDocumentTypes } from '@/features/hr/candidates/document-types'
import { employeesQueryKey, uploadEmployeeDocument, type EmployeeDetail } from './employees-api'

export function EmployeeDocuments({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  return (
    <DocumentsSection documents={employee.documents}>
      <DocumentUploadForm
        types={employeeDocumentTypes}
        upload={(typeId, file) => uploadEmployeeDocument(employee.id, typeId, file)}
        note="Each upload adds a new document; nothing is replaced."
        queryKey={employeesQueryKey}
      />
    </DocumentsSection>
  )
}
