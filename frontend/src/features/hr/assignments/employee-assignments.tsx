import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { AssignSiteDialog } from './assign-site-dialog'
import { AssignmentStatus } from './assignment-status'
import type { Assignment } from './assignments-api'
import { EndAssignmentDialog } from './end-assignment-dialog'

/** Active assignments first, as the API returns them. */
export function EmployeeAssignments({ employeeId, assignments }: Readonly<{ employeeId: string; assignments: Assignment[] }>) {
  const [assigning, setAssigning] = useState(false)
  const [ending, setEnding] = useState<Assignment>()
  // AC-31.15: assigning and ending change the employee (`employees.manage`); the site name links to a page that needs `sites.read`.
  const canManage = useCan('employees.manage')
  const canOpenSite = useCan('sites.read')
  // Same query as the Sites page's default list: active sites only. Fetched only while the dialog is open.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: assigning })

  return (
    <Card aria-label="Site assignments">
      <CardHeader
        title="Site assignments"
        actions={
          canManage && (
            <Button variant="secondary" size="sm" onClick={() => setAssigning(true)}>
              <Plus className="size-4" />
              Assign to a site
            </Button>
          )
        }
      />
      {assignments.length === 0 ? (
        <EmptyState title="Not assigned to any site yet." />
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Site</TableHead>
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
            {assignments.map((a) => (
              <TableRow key={a.id}>
                <TableCell>
                  {canOpenSite ? (
                    <Link to="/app/sites/$siteId" params={{ siteId: a.siteId }} className="font-medium hover:underline">
                      {a.siteName}
                    </Link>
                  ) : (
                    <span className="font-medium">{a.siteName}</span>
                  )}
                </TableCell>
                <TableCell>{a.roleAtSite || <EmptyCell />}</TableCell>
                <TableCell>{formatDate(a.startDate)}</TableCell>
                <TableCell>{a.endDate ? formatDate(a.endDate) : <EmptyCell />}</TableCell>
                <TableCell>
                  <AssignmentStatus isActive={a.isActive} endDate={a.endDate} />
                </TableCell>
                {canManage && (
                  <TableCell>
                    {a.isActive && (
                      <Button variant="ghost" size="sm" aria-label={`End assignment at ${a.siteName}`} onClick={() => setEnding(a)}>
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
          employeeId={employeeId}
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
    </Card>
  )
}
