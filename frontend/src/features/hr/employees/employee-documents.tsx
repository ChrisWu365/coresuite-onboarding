import { employeesQueryKey } from '@/api/query-keys'
import { DocumentsSection } from '@/features/hr/shared/documents-section'
import { DocumentUploadForm } from '@/features/hr/shared/document-upload-form'
import { employeeDocumentTypes } from '@/features/hr/shared/document-types'
import { uploadEmployeeDocument, type EmployeeDetail } from './employees-api'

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
