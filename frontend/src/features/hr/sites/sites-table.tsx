import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { useMemo } from 'react'
import type { Site } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'

type Props = Readonly<{
  sites: Site[]
  /** Undefined for a member without `sites.manage`: the actions column is not shown (AC-31.15). */
  onEdit: ((site: Site) => void) | undefined
}>

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Site>()

export function SitesTable({ sites, onEdit }: Props) {
  const navigate = useNavigate()
  const columns = useMemo(
    () =>
      helper.columns([
        helper.accessor('name', {
          header: 'Name',
          cell: (info) => (
            <Link to="/app/sites/$siteId" params={{ siteId: info.row.original.id }} className="font-medium text-foreground hover:text-accent">
              {info.getValue()}
            </Link>
          ),
        }),
        helper.accessor('address', {
          header: 'Address',
          cell: (info) => info.getValue() || <EmptyCell />,
        }),
        helper.accessor('isActive', {
          header: 'Status',
          cell: (info) => <StatusBadge kind="activation" status={info.getValue() ? "Active" : "Inactive"} />,
        }),
        helper.accessor('updatedAt', {
          header: 'Last updated',
          cell: (info) => formatDateTime(info.getValue()),
        }),
        ...(onEdit
          ? [
            helper.display({
              id: 'actions',
              header: () => <span className="sr-only">Actions</span>,
              cell: ({ row }) => (
                <div className="flex justify-end">
                  <Button variant="ghost" size="sm" aria-label={`Edit ${row.original.name}`} onClick={() => onEdit(row.original)}>
                    Edit
                  </Button>
                </div>
              ),
            }),
            ]
          : []),
      ]),
    [onEdit],
  )
  const table = useTable({ features, columns, data: sites, getRowId: (site) => site.id })

  return (
    <Table>
      <TableHeader>
        {table.getHeaderGroups().map((group) => (
          <TableRow key={group.id} className="hover:bg-transparent">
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
          <ClickableRow key={row.id} onOpen={() => void navigate({ to: '/app/sites/$siteId', params: { siteId: row.original.id } })}>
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
