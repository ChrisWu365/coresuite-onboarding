import { useQuery } from '@tanstack/react-query'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/features/hr/shared/load-error'
import { HsAcknowledgementBadge } from './hs-acknowledgement-badge'
import { HsLinkPanel } from './hs-link-panel'
import { employeeHsAcknowledgementsKey, listEmployeeHsAcknowledgements } from './hs-documents-api'

/** Every H&S row of the employee, all versions, in the server's order (title, then newest version). */
export function EmployeeHsAcknowledgements({ employeeId }: Readonly<{ employeeId: string }>) {
  const rows = useQuery({
    queryKey: employeeHsAcknowledgementsKey(employeeId),
    queryFn: () => listEmployeeHsAcknowledgements(employeeId),
  })

  return (
    <section aria-labelledby="hs-heading" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 id="hs-heading" className="text-sm font-semibold">
        H&amp;S documents
      </h2>
      <HsLinkPanel employeeId={employeeId} />
      {rows.isPending && <p className="text-sm text-slate-600">Loading H&amp;S documents…</p>}
      {rows.isError && !rows.data && (
        <LoadError variant="inline" message="Could not load the H&S documents." onRetry={() => void rows.refetch()} />
      )}
      {rows.data?.length === 0 && <p className="text-sm text-slate-600">No H&amp;S documents assigned.</p>}
      {rows.data && rows.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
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
                  <HsAcknowledgementBadge row={row} />
                </TableCell>
                <TableCell>{formatDateTime(row.assignedAt)}</TableCell>
                <TableCell>{row.acknowledgedAt ? formatDateTime(row.acknowledgedAt) : <EmptyCell />}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </section>
  )
}
