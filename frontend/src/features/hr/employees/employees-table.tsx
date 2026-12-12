import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import type { Employee } from '@/api/employees-list-api'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Employee>()

const columns = helper.columns([
  helper.accessor('fullName', {
    header: 'Name',
    cell: (info) => (
      <Link
        to="/employees/$employeeId"
        params={{ employeeId: info.row.original.id }}
        className="font-medium hover:underline"
        onClick={(event) => event.stopPropagation()}
      >
        {info.getValue()}
      </Link>
    ),
  }),
  helper.accessor('email', { header: 'Email' }),
  helper.accessor('positionTitle', { header: 'Position' }),
  helper.accessor('activeSites', {
    header: 'Active sites',
    cell: (info) => {
      const names = info.getValue().map((site) => site.siteName)
      return names.length ? <span>{names.join(', ')}</span> : <span className="text-muted-foreground">None</span>
    },
  }),
  helper.accessor('lifecycleStatus', {
    header: 'Status',
    cell: (info) => <StatusBadge kind="employee" status={info.getValue()} />,
  }),
  helper.accessor('startDate', {
    header: 'Start date',
    cell: (info) => {
      const value = info.getValue()
      return value ? <span className="text-muted-foreground">{formatDate(value)}</span> : <span className="text-muted-foreground">—</span>
    },
  }),
  helper.accessor('createdAt', {
    header: 'Created (NZ time)',
    cell: (info) => <span className="text-muted-foreground">{formatDateTime(info.getValue())}</span>,
  }),
])

/** Rows keep the order the server sent (newest first); a row click opens the employee. */
export function EmployeesTable({ employees }: Readonly<{ employees: Employee[] }>) {
  const navigate = useNavigate()
  const table = useTable({ features, columns, data: employees, getRowId: (employee) => employee.id })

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
            onClick={() => void navigate({ to: '/employees/$employeeId', params: { employeeId: row.original.id } })}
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
