import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { AssignSiteDialog } from '@/features/hr/assignments/assign-site-dialog'
import { AssignmentStatusBadge } from '@/features/hr/assignments/assignment-status-badge'
import type { Assignment } from '@/features/hr/assignments/assignments-api'
import { EndAssignmentDialog } from '@/features/hr/assignments/end-assignment-dialog'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/sites/format-date-time'
import { listSites, siteListKey } from '@/features/hr/sites/sites-api'
import type { EmployeeDetail } from './employees-api'

/** Active assignments first, as the API returns them. */
export function EmployeeAssignments({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const [assigning, setAssigning] = useState(false)
  const [ending, setEnding] = useState<Assignment>()
  // Same query as the Sites page's default list: active sites only. Fetched only while the dialog is open.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: assigning })

  return (
    <section aria-labelledby="assignments-heading" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex items-center gap-3">
        <h2 id="assignments-heading" className="text-sm font-semibold">
          Site assignments
        </h2>
        <Button size="sm" className="ml-auto" onClick={() => setAssigning(true)}>
          <Plus className="size-4" />
          Assign to a site
        </Button>
      </div>
      {employee.assignments.length === 0 ? (
        <p className="text-sm text-slate-600">Not assigned to any site yet.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Site</TableHead>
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
            {employee.assignments.map((a) => (
              <TableRow key={a.id}>
                <TableCell>
                  <Link to="/sites/$siteId" params={{ siteId: a.siteId }} className="font-medium hover:underline">
                    {a.siteName}
                  </Link>
                </TableCell>
                <TableCell>{a.roleAtSite || <EmptyCell />}</TableCell>
                <TableCell>{formatDate(a.startDate)}</TableCell>
                <TableCell>{a.endDate ? formatDate(a.endDate) : <EmptyCell />}</TableCell>
                <TableCell>
                  <AssignmentStatusBadge isActive={a.isActive} />
                </TableCell>
                <TableCell>
                  {a.isActive && (
                    <Button variant="outline" size="sm" aria-label={`End assignment at ${a.siteName}`} onClick={() => setEnding(a)}>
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
          employeeId={employee.id}
          choices={{
            options: (sites.data ?? []).map((site) => ({ value: site.id, label: site.name })),
            isPending: sites.isPending,
            isError: sites.isError,
            onRetry: () => void sites.refetch(),
          }}
          onClose={() => setAssigning(false)}
        />
      )}
      {ending && <EndAssignmentDialog assignment={ending} siteId={ending.siteId} onClose={() => setEnding(undefined)} />}
    </section>
  )
}
