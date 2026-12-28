import { createFileRoute } from '@tanstack/react-router'
import { useCan } from '@/components/layout/use-can'
import { EmployeeAssignments } from '@/features/hr/assignments/employee-assignments'
import { EmployeeContracts, useEmployeeContracts } from '@/features/hr/contracts/employee-contracts'
import { EmployeeDetailPage } from '@/features/hr/employees/employee-detail-page'
import { EmployeeOutstandingAlert } from '@/features/hr/employees/employee-outstanding-alert'
import { EmployeeHsAcknowledgements, useEmployeeHsAcknowledgements } from '@/features/hr/hs-documents/employee-hs-acknowledgements'
import { HsLinkPanel } from '@/features/hr/hs-documents/hs-link-panel'

export const Route = createFileRoute('/app/employees/$employeeId')({
  staticData: { access: 'employees.read' },
  component: RouteComponent,
})

// Reads the same queries as the contracts and H&S cards (same keys: no extra request) and hands the rows to the employees feature.
// A card whose area the member cannot read is neither shown nor requested (AC-31.15), so it adds nothing to the alert either.
function OutstandingAlert({ employeeId, canSeeHs, canSeeContracts }: Readonly<{ employeeId: string; canSeeHs: boolean; canSeeContracts: boolean }>) {
  const hsRows = useEmployeeHsAcknowledgements(employeeId, canSeeHs)
  const contracts = useEmployeeContracts(employeeId, canSeeContracts)
  return <EmployeeOutstandingAlert hsRows={hsRows.data ?? []} contracts={contracts.data ?? []} hsAction={<HsLinkPanel employeeId={employeeId} />} />
}

function RouteComponent() {
  const { employeeId } = Route.useParams()
  const canSeeHs = useCan('hs.read')
  const canSeeContracts = useCan('contracts.read')
  return (
    <EmployeeDetailPage
      employeeId={employeeId}
      outstanding={(employee) => <OutstandingAlert employeeId={employee.id} canSeeHs={canSeeHs} canSeeContracts={canSeeContracts} />}
      assignments={(employee) => <EmployeeAssignments employeeId={employee.id} assignments={employee.assignments} />}
      contracts={(employee) => (canSeeContracts ? <EmployeeContracts employeeId={employee.id} /> : null)}
      hsDocuments={(employee) => (canSeeHs ? <EmployeeHsAcknowledgements employeeId={employee.id} /> : null)}
    />
  )
}
