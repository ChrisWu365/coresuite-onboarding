import { createFileRoute } from '@tanstack/react-router'
import { EmployeeAssignments } from '@/features/hr/assignments/employee-assignments'
import { EmployeeContracts, useEmployeeContracts } from '@/features/hr/contracts/employee-contracts'
import { EmployeeDetailPage } from '@/features/hr/employees/employee-detail-page'
import { EmployeeOutstandingAlert } from '@/features/hr/employees/employee-outstanding-alert'
import { EmployeeHsAcknowledgements, useEmployeeHsAcknowledgements } from '@/features/hr/hs-documents/employee-hs-acknowledgements'
import { HsLinkPanel } from '@/features/hr/hs-documents/hs-link-panel'

export const Route = createFileRoute('/employees/$employeeId')({
  component: RouteComponent,
})

// Reads the same queries as the contracts and H&S cards (same keys: no extra request) and hands the rows to the employees feature.
function OutstandingAlert({ employeeId }: Readonly<{ employeeId: string }>) {
  const hsRows = useEmployeeHsAcknowledgements(employeeId)
  const contracts = useEmployeeContracts(employeeId)
  return <EmployeeOutstandingAlert hsRows={hsRows.data ?? []} contracts={contracts.data ?? []} hsAction={<HsLinkPanel employeeId={employeeId} />} />
}

function RouteComponent() {
  const { employeeId } = Route.useParams()
  return (
    <EmployeeDetailPage
      employeeId={employeeId}
      outstanding={(employee) => <OutstandingAlert employeeId={employee.id} />}
      assignments={(employee) => <EmployeeAssignments employeeId={employee.id} assignments={employee.assignments} />}
      contracts={(employee) => <EmployeeContracts employeeId={employee.id} />}
      hsDocuments={(employee) => <EmployeeHsAcknowledgements employeeId={employee.id} />}
    />
  )
}
