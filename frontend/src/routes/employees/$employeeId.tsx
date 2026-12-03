import { createFileRoute } from '@tanstack/react-router'
import { EmployeeDetailPage } from '@/features/hr/employees/employee-detail-page'

export const Route = createFileRoute('/employees/$employeeId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { employeeId } = Route.useParams()
  return <EmployeeDetailPage employeeId={employeeId} />
}
