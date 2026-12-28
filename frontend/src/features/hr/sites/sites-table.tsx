import { Link } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { useMemo } from 'react'
import type { Site } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'

type Props = Readonly<{
  sites: Site[]
  /** Disables the row actions while an activate/deactivate call is running. */
  busy: boolean
  /** Both are undefined for a member without `sites.manage`: the actions column is not shown (AC-31.15). */
  onEdit: ((site: Site) => void) | undefined
  onSetActive: ((site: Site, isActive: boolean) => void) | undefined
}>

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Site>()

export function SitesTable({ sites, busy, onEdit, onSetActive }: Props) {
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
        ...(onEdit && onSetActive
          ? [
            helper.display({
              id: 'actions',
              header: () => <span className="sr-only">Actions</span>,
              cell: ({ row }) => {
                const site = row.original
                const verb = site.isActive ? 'Deactivate' : 'Activate'
                return (
                  <div className="flex justify-end gap-1">
                    <Button variant="ghost" size="sm" aria-label={`Edit ${site.name}`} onClick={() => onEdit(site)}>
                      Edit
                    </Button>
                    <Button
                      variant="ghost"
                      size="sm"
                      disabled={busy}
                      aria-label={`${verb} ${site.name}`}
                      onClick={() => onSetActive(site, !site.isActive)}
                    >
                      {verb}
                    </Button>
                  </div>
                )
              },
            }),
            ]
          : []),
      ]),
    [busy, onEdit, onSetActive],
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
          <TableRow key={row.id}>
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
