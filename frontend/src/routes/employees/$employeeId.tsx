import { createFileRoute } from '@tanstack/react-router'
import { EmployeeAssignments } from '@/features/hr/assignments/employee-assignments'
import { EmployeeDetailPage } from '@/features/hr/employees/employee-detail-page'

export const Route = createFileRoute('/employees/$employeeId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { employeeId } = Route.useParams()
  return (
    <EmployeeDetailPage
      employeeId={employeeId}
      assignments={(employee) => <EmployeeAssignments employeeId={employee.id} assignments={employee.assignments} />}
    />
  )
}
