import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { EmployeeAssignments } from './employee-assignments'
import { EmployeeDetailsCard } from './employee-details-card'
import { EmployeeDocuments } from './employee-documents'
import { EmployeeFormSheet } from './employee-form-sheet'
import { EmployeeHistory } from './employee-history'
import { EmployeeApiError, employeeDetailKey, getEmployee } from './employees-api'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function EmployeeDetailPage({ employeeId }: Readonly<{ employeeId: string }>) {
  const [editing, setEditing] = useState(false)
  const employee = useQuery({
    queryKey: employeeDetailKey(employeeId),
    queryFn: () => getEmployee(employeeId),
    // A missing employee will not appear on retry.
    retry: (count, error) => !(error instanceof EmployeeApiError && error.status === 404) && count < 1,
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
        <div className="flex flex-col items-center gap-3">
          <p role="alert" className={messageClass}>
            {notFound ? 'Employee not found' : 'Could not load the employee. Reload the page to try again.'}
          </p>
          {!notFound && (
            <Button variant="outline" size="sm" onClick={() => void employee.refetch()}>
              Retry
            </Button>
          )}
        </div>
      )}
      {employee.data && (
        <>
          <EmployeeDetailsCard employee={employee.data} onEdit={() => setEditing(true)} />
          <EmployeeAssignments employee={employee.data} />
          <EmployeeDocuments employee={employee.data} />
          <EmployeeHistory history={employee.data.history} />
          {editing && <EmployeeFormSheet employee={employee.data} open onClose={() => setEditing(false)} />}
        </>
      )}
    </div>
  )
}
