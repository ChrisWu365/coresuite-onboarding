import { employeesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { DocumentsSection } from '@/features/hr/shared/documents-section'
import { DocumentUploadForm } from '@/features/hr/shared/document-upload-form'
import { employeeDocumentTypes } from '@/features/hr/shared/document-types'
import { uploadEmployeeDocument, type EmployeeDetail } from './employees-api'

export function EmployeeDocuments({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  // The form decides what to show without the permission: a refused upload's message must outlive the button (AC-31.21).
  const canManage = useCan('employees.manage')
  return (
    <DocumentsSection documents={employee.documents}>
      <DocumentUploadForm
        askOnLeave
        permitted={canManage}
        types={employeeDocumentTypes}
        upload={(typeId, file) => uploadEmployeeDocument(employee.id, typeId, file)}
        note="Each upload adds a new document; nothing is replaced."
        queryKey={employeesQueryKey}
      />
    </DocumentsSection>
  )
}
