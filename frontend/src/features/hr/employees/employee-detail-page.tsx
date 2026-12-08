import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { EmployeeApiError } from '@/api/employee-api-error'
import { employeeDetailKey } from '@/api/query-keys'
import { LoadError } from '@/features/hr/shared/load-error'
import { EmployeeDetailsCard } from './employee-details-card'
import { EmployeeDocuments } from './employee-documents'
import { EmployeePayrollCard } from './employee-payroll-card'
import { EmployeeFormSheet } from './employee-form-sheet'
import { EmployeeHistory } from './employee-history'
import { getEmployee, type EmployeeDetail } from './employees-api'

const messageClass = 'p-12 text-center text-sm text-slate-600'

type Props = Readonly<{
  employeeId: string
  /** The site assignments section: composed by the route, because it belongs to another feature. */
  assignments: (employee: EmployeeDetail) => ReactNode
  /** The contracts section: composed by the route, like the assignments. */
  contracts: (employee: EmployeeDetail) => ReactNode
  /** The H&S documents section: composed by the route, like the contracts. */
  hsDocuments: (employee: EmployeeDetail) => ReactNode
}>

export function EmployeeDetailPage({ employeeId, assignments, contracts, hsDocuments }: Props) {
  const [editing, setEditing] = useState(false)
  const employee = useQuery({
    queryKey: employeeDetailKey(employeeId),
    queryFn: () => getEmployee(employeeId),
  })
  const notFound = employee.error instanceof EmployeeApiError && employee.error.status === 404

  return (
    <div className="flex flex-col gap-6">
      <Link to="/employees" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to employees
      </Link>
      {employee.isPending && <p className={messageClass}>Loading…</p>}
      {employee.isError && !employee.data && (
        <LoadError
          message={notFound ? 'Employee not found' : 'Could not load the employee. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void employee.refetch()}
        />
      )}
      {employee.data && (
        <>
          <EmployeeDetailsCard employee={employee.data} onEdit={() => setEditing(true)} />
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
