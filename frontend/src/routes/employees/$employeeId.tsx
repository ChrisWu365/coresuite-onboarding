import { createFileRoute } from '@tanstack/react-router'
import { EmployeeAssignments } from '@/features/hr/assignments/employee-assignments'
import { EmployeeContracts } from '@/features/hr/contracts/employee-contracts'
import { EmployeeDetailPage } from '@/features/hr/employees/employee-detail-page'
import { EmployeeHsAcknowledgements } from '@/features/hr/hs-documents/employee-hs-acknowledgements'

export const Route = createFileRoute('/employees/$employeeId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { employeeId } = Route.useParams()
  return (
    <EmployeeDetailPage
      employeeId={employeeId}
      assignments={(employee) => <EmployeeAssignments employeeId={employee.id} assignments={employee.assignments} />}
      contracts={(employee) => <EmployeeContracts employeeId={employee.id} />}
      hsDocuments={(employee) => <EmployeeHsAcknowledgements employeeId={employee.id} />}
    />
  )
}
