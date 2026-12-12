import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { AssignSiteDialog } from './assign-site-dialog'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import type { Assignment } from './assignments-api'
import { EndAssignmentDialog } from './end-assignment-dialog'

/** Active assignments first, as the API returns them. */
export function EmployeeAssignments({ employeeId, assignments }: Readonly<{ employeeId: string; assignments: Assignment[] }>) {
  const [assigning, setAssigning] = useState(false)
  const [ending, setEnding] = useState<Assignment>()
  // Same query as the Sites page's default list: active sites only. Fetched only while the dialog is open.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: assigning })

  return (
    <Card aria-label="Site assignments">
      <CardHeader
        title="Site assignments"
        actions={
          <Button variant="secondary" size="sm" onClick={() => setAssigning(true)}>
            <Plus className="size-4" />
            Assign to a site
          </Button>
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
              <TableHead>
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {assignments.map((a) => (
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
                  <StatusBadge kind="assignment" status={a.isActive ? 'Active' : 'Ended'} />
                </TableCell>
                <TableCell>
                  {a.isActive && (
                    <Button variant="ghost" size="sm" aria-label={`End assignment at ${a.siteName}`} onClick={() => setEnding(a)}>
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
