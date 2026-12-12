import { createFileRoute } from '@tanstack/react-router'
import type { LifecycleStatus } from '@/api/employees-list-api'
import { EmployeesPage } from '@/features/hr/employees/employees-page'
import { lifecycleStatuses } from '@/features/hr/employees/employees-api'

// `status` is absent for the default tab (Current).
type EmployeesSearch = { status?: LifecycleStatus }

export const Route = createFileRoute('/employees/')({
  // An unrecognised value falls back to Current instead of an error page.
  validateSearch: (search: Record<string, unknown>): EmployeesSearch => ({
    status: lifecycleStatuses.find((status) => status === search.status),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const { status } = Route.useSearch()
  const navigate = Route.useNavigate()
  return <EmployeesPage status={status} onStatusChange={(next) => void navigate({ search: { status: next } })} />
}
