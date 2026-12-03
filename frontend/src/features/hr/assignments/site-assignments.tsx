import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { employeeListKey, listEmployees } from '@/api/employees-list-api'
import { siteAssignmentsKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/features/hr/shared/load-error'
import { AssignSiteDialog } from './assign-site-dialog'
import { AssignmentStatusBadge } from './assignment-status-badge'
import { listSiteAssignments, type SiteAssignment } from './assignments-api'
import { EndAssignmentDialog } from './end-assignment-dialog'

type Props = Readonly<{ siteId: string; isActive: boolean }>

/** Who works at the site, active first as the API returns it. An inactive site cannot take new assignments (the server answers 409). */
export function SiteAssignments({ siteId, isActive }: Props) {
  const [assigning, setAssigning] = useState(false)
  const [ending, setEnding] = useState<SiteAssignment>()
  // Employee choices are fetched only while the dialog is open.
  const employees = useQuery({
    queryKey: employeeListKey(),
    queryFn: () => listEmployees(),
    enabled: assigning,
  })
  const assignments = useQuery({ queryKey: siteAssignmentsKey(siteId), queryFn: () => listSiteAssignments(siteId) })

  return (
    <section aria-labelledby="site-assignments-heading" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex items-center gap-3">
        <h2 id="site-assignments-heading" className="text-sm font-semibold">
          Assignments
        </h2>
        {isActive && (
          <Button size="sm" className="ml-auto" onClick={() => setAssigning(true)}>
            <Plus className="size-4" />
            Assign employee
          </Button>
        )}
      </div>
      {assignments.isPending && <p className="text-sm text-slate-600">Loading assignments…</p>}
      {assignments.isError && !assignments.data && (
        <LoadError
          message="Could not load the assignments. Reload the page to try again."
          onRetry={() => void assignments.refetch()}
          variant="inline"
        />
      )}
      {assignments.data?.length === 0 && <p className="text-sm text-slate-600">Nobody has been assigned to this site yet.</p>}
      {assignments.data && assignments.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Employee</TableHead>
              <TableHead>Position</TableHead>
              <TableHead>Role at site</TableHead>
              <TableHead>Start</TableHead>
              <TableHead>End</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {assignments.data.map((a) => (
              <TableRow key={a.id}>
                <TableCell>
                  <Link to="/employees/$employeeId" params={{ employeeId: a.employeeId }} className="font-medium hover:underline">
                    {a.employeeName}
                  </Link>
                </TableCell>
                <TableCell>{a.positionTitle}</TableCell>
                <TableCell>{a.roleAtSite || <EmptyCell />}</TableCell>
                <TableCell>{formatDate(a.startDate)}</TableCell>
                <TableCell>{a.endDate ? formatDate(a.endDate) : <EmptyCell />}</TableCell>
                <TableCell>
                  <AssignmentStatusBadge isActive={a.isActive} />
                </TableCell>
                <TableCell>
                  {a.isActive && (
                    <Button variant="outline" size="sm" aria-label={`End assignment of ${a.employeeName}`} onClick={() => setEnding(a)}>
                      End
                    </Button>
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {assigning && (
        <AssignSiteDialog
          siteId={siteId}
          choices={{
            options: (employees.data ?? []).map((employee) => ({ value: employee.id, label: employee.fullName })),
            isPending: employees.isPending,
            isError: employees.isError,
            onRetry: () => void employees.refetch(),
          }}
          onClose={() => setAssigning(false)}
        />
      )}
      {ending && <EndAssignmentDialog assignment={ending} siteId={siteId} onClose={() => setEnding(undefined)} />}
    </section>
  )
}
