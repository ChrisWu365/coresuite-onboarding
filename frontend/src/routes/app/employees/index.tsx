import { createFileRoute } from '@tanstack/react-router'
import type { LifecycleStatus } from '@/api/employees-list-api'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { EmployeesPage } from '@/features/hr/employees/employees-page'
import { lifecycleStatuses } from '@/features/hr/employees/employees-api'
import { employeeTaskSlugs, type EmployeeTaskSlug } from '@/features/hr/employees/employee-tasks'

// `status` is absent for the default tab (Current), `site` for all sites.
type EmployeesSearch = { status?: LifecycleStatus; site?: string; task?: EmployeeTaskSlug }

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export const Route = createFileRoute('/app/employees/')({
  staticData: { access: 'employees.read' },
  // An unrecognised value falls back to Current instead of an error page.
  validateSearch: (search: Record<string, unknown>): EmployeesSearch => ({
    status: lifecycleStatuses.find((status) => status === search.status),
    site: typeof search.site === 'string' && (search.site === notAssignedSite || uuid.test(search.site)) ? search.site : undefined,
    task: employeeTaskSlugs.find((task) => task === search.task),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const { status, site, task } = Route.useSearch()
  const navigate = Route.useNavigate()
  // `state: true` keeps the search text, which lives in the history entry.
  return (
    <EmployeesPage
      status={status}
      onStatusChange={(next) => void navigate({ search: { status: next, site }, state: true })}
      site={site ?? ''}
      onSiteChange={(next) => void navigate({ search: { status, site: next || undefined }, state: true })}
      task={task}
      onRemoveTask={() => void navigate({ search: {}, state: true })}
    />
  )
}
