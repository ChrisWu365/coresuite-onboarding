import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import type { Candidate } from './candidates-api'

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Candidate>()

const dash = <span className="text-muted-foreground">—</span>

const columns = helper.columns([
  helper.accessor('fullName', {
    header: 'Name',
    cell: (info) => (
      <Link
        to="/candidates/$candidateId"
        params={{ candidateId: info.row.original.id }}
        className="font-medium hover:underline"
        onClick={(event) => event.stopPropagation()}
      >
        {info.getValue()}
      </Link>
    ),
  }),
  helper.accessor('email', { header: 'Email' }),
  helper.accessor('positionTitle', { header: 'Position' }),
  helper.accessor('status', { header: 'Status', cell: (info) => <StatusBadge kind="candidate" status={info.getValue()} /> }),
  helper.accessor('submittedAt', {
    header: 'Submitted (NZ time)',
    cell: (info) => {
      const value = info.getValue()
      return value ? <span className="text-muted-foreground">{formatDateTime(value)}</span> : dash
    },
  }),
  helper.accessor('createdAt', {
    header: 'Created (NZ time)',
    cell: (info) => <span className="text-muted-foreground">{formatDateTime(info.getValue())}</span>,
  }),
])

/** Rows keep the order the server sent (newest first); a row click opens the candidate. */
export function CandidatesTable({ candidates }: Readonly<{ candidates: Candidate[] }>) {
  const navigate = useNavigate()
  const table = useTable({ features, columns, data: candidates, getRowId: (candidate) => candidate.id })

  return (
    <Table>
      <TableHeader>
        {table.getHeaderGroups().map((group) => (
          <TableRow key={group.id}>
            {group.headers.map((header) => (
              <TableHead key={header.id}>
                <table.FlexRender header={header} />
              </TableHead>
            ))}
          </TableRow>
        ))}
      </TableHeader>
      <TableBody>
        {table.getRowModel().rows.map((row) => (
          <TableRow
            key={row.id}
            className="cursor-pointer"
            onClick={() => void navigate({ to: '/candidates/$candidateId', params: { candidateId: row.original.id } })}
          >
            {row.getAllCells().map((cell) => (
              <TableCell key={cell.id}>
                <table.FlexRender cell={cell} />
              </TableCell>
            ))}
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
