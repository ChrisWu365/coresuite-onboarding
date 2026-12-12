import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Pencil } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeeDetailKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { EmployeeDetailsCard } from './employee-details-card'
import { EmployeeDocuments } from './employee-documents'
import { EmployeePayrollCard } from './employee-payroll-card'
import { EmployeeFormSheet } from './employee-form-sheet'
import { EmployeeHistory } from './employee-history'
import { OffboardingActions } from './offboarding-actions'
import { getEmployee, type EmployeeDetail } from './employees-api'
import { Loading } from '@/components/ui/loading'

type Props = Readonly<{
  employeeId: string
  /** The site assignments section: composed by the route, because it belongs to another feature. */
  assignments: (employee: EmployeeDetail) => ReactNode
  /** The contracts section: composed by the route, like the assignments. */
  contracts: (employee: EmployeeDetail) => ReactNode
  /** The H&S documents section: composed by the route, like the contracts. */
  hsDocuments: (employee: EmployeeDetail) => ReactNode
}>

const listCrumb = (
  <Link key="list" to="/employees" className="text-accent hover:underline">
    Employees
  </Link>
)

export function EmployeeDetailPage({ employeeId, assignments, contracts, hsDocuments }: Props) {
  const [editing, setEditing] = useState(false)
  const employee = useQuery({
    queryKey: employeeDetailKey(employeeId),
    queryFn: () => getEmployee(employeeId),
  })
  const data = employee.data
  const notFound = employee.error instanceof EmployeeApiError && employee.error.status === 404

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={data?.fullName ?? 'Employee'}
        breadcrumb={data ? [listCrumb, <span key="current">{data.fullName}</span>] : [listCrumb]}
        meta={data && <StatusBadge kind="employee" status={data.lifecycleStatus} />}
        actions={
          data && (
            <>
              <OffboardingActions employee={data} />
              <Button variant="secondary" size="sm" onClick={() => setEditing(true)}>
                <Pencil className="size-4" />
                Edit profile
              </Button>
            </>
          )
        }
      />
      {employee.isPending && <Loading />}
      {employee.isError && !employee.data && (
        <LoadError
          message={notFound ? 'Employee not found' : 'Could not load the employee. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void employee.refetch()}
        />
      )}
      {employee.data && (
        <>
          <EmployeeDetailsCard employee={employee.data} />
          <EmployeePayrollCard employee={employee.data} />
          {assignments(employee.data)}
          {contracts(employee.data)}
          {hsDocuments(employee.data)}
          <EmployeeDocuments employee={employee.data} />
          <EmployeeHistory history={employee.data.history} />
          {editing && <EmployeeFormSheet employee={employee.data} open onClose={() => setEditing(false)} />}
        </>
      )}
    </div>
  )
}
