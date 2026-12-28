import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { employeeChoicesKey, listEmployeeChoices } from '@/api/employees-list-api'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/components/ui/load-error'
import { AssignSiteDialog } from './assign-site-dialog'
import { AssignmentStatus } from './assignment-status'
import type { SiteAssignment } from './assignments-api'
import { EndAssignmentDialog } from './end-assignment-dialog'
import { useSiteAssignments } from './use-site-assignments'

type Props = Readonly<{ siteId: string; isActive: boolean }>

/** Who works at the site, active first as the API returns it. An inactive site cannot take new assignments (the server answers 409). */
export function SiteAssignments({ siteId, isActive }: Props) {
  const [assigning, setAssigning] = useState(false)
  const [ending, setEnding] = useState<SiteAssignment>()
  // AC-31.15: assigning and ending change the employee, so they need `employees.manage`, not `sites.manage`.
  const canManage = useCan('employees.manage')
  // Employee choices are fetched only while the dialog is open.
  const employees = useQuery({
    queryKey: employeeChoicesKey,
    queryFn: listEmployeeChoices,
    enabled: assigning,
  })
  const assignments = useSiteAssignments(siteId)

  return (
    <Card aria-label="Assignments">
      <CardHeader
        title="Assignments"
        actions={
          isActive && canManage && (
            <Button size="sm" onClick={() => setAssigning(true)}>
              <Plus className="size-4" />
              Assign employee
            </Button>
          )
        }
      />
      {assignments.isPending && <CardContent className="text-sm text-muted-foreground">Loading assignments…</CardContent>}
      {assignments.isError && !assignments.data && (
        <CardContent>
        <LoadError
          message="Could not load the assignments. Reload the page to try again."
          onRetry={() => void assignments.refetch()}
          variant="inline"
        />
        </CardContent>
      )}
      {assignments.data?.length === 0 && <EmptyState title="Nobody has been assigned to this site yet." />}
      {assignments.data && assignments.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead>Employee</TableHead>
              <TableHead>Position</TableHead>
              <TableHead>Role at site</TableHead>
              <TableHead>Start</TableHead>
              <TableHead>End</TableHead>
              <TableHead>Status</TableHead>
              {canManage && (
                <TableHead>
                  <span className="sr-only">Actions</span>
                </TableHead>
              )}
            </TableRow>
          </TableHeader>
          <TableBody>
            {assignments.data.map((a) => (
              <TableRow key={a.id}>
                <TableCell>
                  <Link to="/app/employees/$employeeId" params={{ employeeId: a.employeeId }} className="font-medium text-foreground hover:text-accent">
                    {a.employeeName}
                  </Link>
                </TableCell>
                <TableCell>{a.positionTitle}</TableCell>
                <TableCell>{a.roleAtSite || <EmptyCell />}</TableCell>
                <TableCell>{formatDate(a.startDate)}</TableCell>
                <TableCell>{a.endDate ? formatDate(a.endDate) : <span className="text-muted-foreground">Ongoing</span>}</TableCell>
                <TableCell>
                  <AssignmentStatus isActive={a.isActive} endDate={a.endDate} />
                </TableCell>
                {canManage && (
                  <TableCell className="text-right">
                    {a.isActive && (
                      <Button variant="ghost" size="sm" aria-label={`End assignment of ${a.employeeName}`} onClick={() => setEnding(a)}>
                        End
                      </Button>
                    )}
                  </TableCell>
                )}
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
    </Card>
  )
}
