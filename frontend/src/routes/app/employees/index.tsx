import { createFileRoute } from '@tanstack/react-router'
import type { LifecycleStatus } from '@/api/employees-list-api'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { BulkBar } from '@/features/hr/bulk-actions/bulk-bar'
import { EmployeesPage } from '@/features/hr/employees/employees-page'
import { lifecycleStatuses } from '@/features/hr/employees/employees-api'
import { employeeTaskSlugs, type EmployeeTaskSlug } from '@/features/hr/employees/employee-tasks'
import { pageParam } from '@/lib/page-param'

// `status` is absent for the default tab (Current), `site` for all sites, `sort` for newest first, `page` for page 1.
const sorts = ['Name', 'StartDate'] as const
type EmployeesSearch = { status?: LifecycleStatus; site?: string; task?: EmployeeTaskSlug; sort?: (typeof sorts)[number]; page?: number }

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export const Route = createFileRoute('/app/employees/')({
  staticData: { access: 'employees.read' },
  // An unrecognised value falls back to Current instead of an error page.
  validateSearch: (search: Record<string, unknown>): EmployeesSearch => ({
    status: lifecycleStatuses.find((status) => status === search.status),
    site: typeof search.site === 'string' && (search.site === notAssignedSite || uuid.test(search.site)) ? search.site : undefined,
    task: employeeTaskSlugs.find((task) => task === search.task),
    sort: sorts.find((sort) => sort === search.sort),
    page: pageParam(search.page),
  }),
  component: RouteComponent,
})

function RouteComponent() {
  const { status, site, task, sort, page = 1 } = Route.useSearch()
  const navigate = Route.useNavigate()
  // `state: true` keeps the search text, which lives in the history entry. Only paging keeps `page`.
  const change = (search: EmployeesSearch) => void navigate({ search, state: true })
  return (
    <EmployeesPage
      bulkBar={(list) => <BulkBar {...list} />}
      status={status}
      onStatusChange={(next) => change({ status: next, site, sort })}
      site={site ?? ''}
      onSiteChange={(next) => change({ status, site: next || undefined, sort })}
      task={task}
      onRemoveTask={() => change({ sort })}
      sort={sort}
      onSortChange={(next) => change({ status, site, task, sort: next })}
      page={page}
      onPageChange={(next) => change({ status, site, task, sort, page: next > 1 ? next : undefined })}
    />
  )
}
