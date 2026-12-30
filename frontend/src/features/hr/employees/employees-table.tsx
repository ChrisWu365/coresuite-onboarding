import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import type { Employee } from '@/api/employees-list-api'
import { Avatar } from '@/components/ui/avatar'
import { Chip } from '@/components/ui/chip'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { SelectPageCell, SelectRowCell, type TableSelection } from '@/features/hr/shared/selection-cells'

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Employee>()

const columns = helper.columns([
  helper.accessor('fullName', {
    header: 'Name',
    cell: (info) => (
      <div className="flex items-center gap-2.5">
        <Avatar name={info.getValue()} />
        <Link
          to="/app/employees/$employeeId"
          params={{ employeeId: info.row.original.id }}
          className="font-medium text-foreground hover:underline"
        >
          {info.getValue()}
        </Link>
      </div>
    ),
  }),
  helper.accessor('positionTitle', { header: 'Position' }),
  helper.accessor('activeSites', {
    header: 'Sites',
    cell: (info) =>
      info.getValue().length ? (
        <div className="flex flex-wrap gap-1">
          {info.getValue().map((site) => (
            <Chip key={site.siteId}>{site.siteName}</Chip>
          ))}
        </div>
      ) : (
        <span className="font-medium text-warning">Not assigned</span>
      ),
  }),
  helper.accessor('lifecycleStatus', {
    header: 'Status',
    cell: (info) => <StatusBadge kind="employee" status={info.getValue()} />,
  }),
  helper.accessor('startDate', {
    header: 'Start date',
    cell: (info) => {
      const value = info.getValue()
      return value ? <span className="tabular-nums">{formatDate(value)}</span> : <EmptyCell />
    },
  }),
])

/** Rows keep the order the server sent (newest first); a row click opens the employee, like the name link. */
export function EmployeesTable({ employees, selection }: Readonly<{ employees: Employee[]; selection?: TableSelection }>) {
  const navigate = useNavigate()
  const table = useTable({ features, columns, data: employees, getRowId: (employee) => employee.id })

  return (
    <Table>
      <TableHeader>
        {table.getHeaderGroups().map((group) => (
          <TableRow key={group.id} className="hover:bg-transparent">
            {selection && <SelectPageCell selection={selection} pageIds={employees.map((employee) => employee.id)} />}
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
          <ClickableRow key={row.id} onOpen={() => void navigate({ to: '/app/employees/$employeeId', params: { employeeId: row.original.id } })}>
            {selection && <SelectRowCell selection={selection} id={row.original.id} name={row.original.fullName} />}
            {row.getAllCells().map((cell) => (
              <TableCell key={cell.id}>
                <table.FlexRender cell={cell} />
              </TableCell>
            ))}
          </ClickableRow>
        ))}
      </TableBody>
    </Table>
  )
}
