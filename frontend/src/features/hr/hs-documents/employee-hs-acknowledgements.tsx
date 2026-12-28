import { useQuery } from '@tanstack/react-query'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { HsLinkPanel } from './hs-link-panel'
import { employeeHsAcknowledgementsKey, listEmployeeHsAcknowledgements } from './hs-documents-api'
import { Loading } from '@/components/ui/loading'

/** The employee's H&S rows. The card and the page's outstanding alert read it through this one query (same key, one request). */
export function useEmployeeHsAcknowledgements(employeeId: string, enabled = true) {
  return useQuery({
    queryKey: employeeHsAcknowledgementsKey(employeeId),
    queryFn: () => listEmployeeHsAcknowledgements(employeeId),
    enabled,
  })
}

/** Every H&S row of the employee, all versions, in the server's order (title, then newest version). */
export function EmployeeHsAcknowledgements({ employeeId }: Readonly<{ employeeId: string }>) {
  const rows = useEmployeeHsAcknowledgements(employeeId)
  // AC-22.8: superseded rows are history, not work: they count neither as outstanding nor in the total.
  const current = rows.data?.filter((row) => !row.isSuperseded) ?? []
  const outstanding = current.filter((row) => row.status === 'Pending').length

  return (
    <Card aria-label="H&S documents" id="hs-card" tabIndex={-1}>
      <CardHeader
        title="H&amp;S documents"
        actions={outstanding > 0 && <span className="text-[13px] text-muted-foreground">{outstanding} of {current.length} outstanding</span>}
      />
      <CardContent className="flex flex-col gap-3">
        <HsLinkPanel employeeId={employeeId} />
        {rows.isPending && <Loading compact>Loading H&amp;S documents…</Loading>}
        {rows.isError && !rows.data && (
          <LoadError variant="inline" message="Could not load the H&S documents." onRetry={() => void rows.refetch()} />
        )}
      </CardContent>
      {rows.data?.length === 0 && <EmptyState title="No H&amp;S documents assigned." />}
      {rows.data && rows.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead>Title</TableHead>
              <TableHead>Version</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Assigned</TableHead>
              <TableHead>Acknowledged</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.data.map((row) => (
              <TableRow key={row.id}>
                <TableCell>{row.title}</TableCell>
                <TableCell>v{row.version}</TableCell>
                <TableCell>
                  <StatusBadge kind="hsAcknowledgement" status={row.isSuperseded ? 'Superseded' : row.status} />
                </TableCell>
                <TableCell>{formatDateTime(row.assignedAt)}</TableCell>
                <TableCell>{row.acknowledgedAt ? formatDateTime(row.acknowledgedAt) : <EmptyCell />}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </Card>
  )
}
