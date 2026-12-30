import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { useState, type ReactNode } from 'react'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeeDetailKey } from '@/api/query-keys'
import { DetailColumns } from '@/components/layout/detail-columns'
import { PageHeader } from '@/components/layout/page-header'
import { LoadError } from '@/components/ui/load-error'
import { isWithheld } from '@/features/hr/shared/withheld'
import { SensitiveViewsLog } from '@/features/hr/shared/sensitive-views-log'
import { Loading } from '@/components/ui/loading'
import { EmployeeEmergencyCard, EmployeeOffboardingCard, EmployeePersonalCard } from './employee-details-card'
import { EmployeeDocuments } from './employee-documents'
import { EmployeeFormSheet } from './employee-form-sheet'
import { EmployeeHeader } from './employee-header'
import { EmployeeHistory } from './employee-history'
import { EmployeePayrollCard } from './employee-payroll-card'
import { LastDayPassedAlert } from './last-day-passed-alert'
import { getEmployee, type EmployeeDetail } from './employees-api'

type Props = Readonly<{
  employeeId: string
  /** The message after an activation (AC-48.9): composed by the route, because it reads other features. */
  message?: (employee: EmployeeDetail) => ReactNode
  /** The warning under the header while something is outstanding: composed by the route, because it reads other features' data. */
  outstanding: (employee: EmployeeDetail) => ReactNode
  /** The site assignments section: composed by the route, because it belongs to another feature. */
  assignments: (employee: EmployeeDetail) => ReactNode
  /** The contracts section: composed by the route, like the assignments. */
  contracts: (employee: EmployeeDetail) => ReactNode
  /** The H&S documents section: composed by the route, like the contracts. */
  hsDocuments: (employee: EmployeeDetail) => ReactNode
}>

const listCrumb = (
  <Link key="list" to="/app/employees" className="text-accent hover:underline">
    Employees
  </Link>
)

export function EmployeeDetailPage({ employeeId, message, outstanding, assignments, contracts, hsDocuments }: Props) {
  const [editing, setEditing] = useState(false)
  const employee = useQuery({
    queryKey: employeeDetailKey(employeeId),
    queryFn: () => getEmployee(employeeId),
  })
  const notFound = employee.error instanceof EmployeeApiError && employee.error.status === 404
  // AC-55.18: a person who is not found any more (gone from the member's sites) does not stay on screen from the last read.
  const data = notFound ? undefined : employee.data
  // AC-55.16: documents, history, right to work, payroll and offboarding notes are not in the answer at all.
  const hidden = isWithheld(data?.withheld, 'Records')

  return (
    <div className="flex flex-col gap-5">
      {!data && <PageHeader title="Employee" breadcrumb={[listCrumb]} />}
      {employee.isPending && <Loading />}
      {employee.isError && !data && (
        <LoadError
          message={notFound ? 'Employee not found' : 'Could not load the employee. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void employee.refetch()}
        />
      )}
      {data && (
        <>
          <EmployeeHeader employee={data} breadcrumb={[listCrumb]} onEdit={() => setEditing(true)} />
          {message?.(data)}
          {!hidden && <LastDayPassedAlert employee={data} />}
          {outstanding(data)}
          <DetailColumns
            main={
              <>
                {assignments(data)}
                {contracts(data)}
                {hsDocuments(data)}
                {hidden ? (
                  <p className="text-[13px] text-muted-foreground">
                    Documents, history, right to work and payroll are hidden, because you see only the people at your sites.
                  </p>
                ) : (
                  <>
                    <EmployeeDocuments employee={data} />
                    <SensitiveViewsLog subject="employees" id={data.id} />
                  </>
                )}
              </>
            }
            side={
              <>
                <EmployeePersonalCard employee={data} />
                <EmployeeEmergencyCard employee={data} />
                {!hidden && (
                  <>
                    <EmployeePayrollCard employee={data} />
                    <EmployeeOffboardingCard employee={data} />
                    <EmployeeHistory history={data.history} />
                  </>
                )}
              </>
            }
          />
          {editing && <EmployeeFormSheet employee={data} open onClose={() => setEditing(false)} />}
        </>
      )}
    </div>
  )
}
