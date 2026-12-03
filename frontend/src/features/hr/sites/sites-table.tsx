import { Link } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { useMemo } from 'react'
import type { Site } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDateTime } from '@/features/hr/shared/format-date-time'

type Props = Readonly<{
  sites: Site[]
  /** Disables the row actions while an activate/deactivate call is running. */
  busy: boolean
  onEdit: (site: Site) => void
  onSetActive: (site: Site, isActive: boolean) => void
}>

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Site>()

const badgeBase = 'inline-flex rounded-full border px-2.5 py-0.5 text-xs font-medium'

function StatusBadge({ isActive }: Readonly<{ isActive: boolean }>) {
  return isActive ? (
    <span className={`${badgeBase} border-emerald-200 bg-emerald-50 text-emerald-700`}>Active</span>
  ) : (
    <span className={`${badgeBase} border-rose-200 bg-rose-50 text-rose-700`}>Inactive</span>
  )
}

export function SitesTable({ sites, busy, onEdit, onSetActive }: Props) {
  const columns = useMemo(
    () =>
      helper.columns([
        helper.accessor('name', {
          header: 'Name',
          cell: (info) => (
            <Link to="/sites/$siteId" params={{ siteId: info.row.original.id }} className="font-medium hover:underline">
              {info.getValue()}
            </Link>
          ),
        }),
        helper.accessor('address', {
          header: 'Address',
          cell: (info) => info.getValue() || <span className="text-slate-400">—</span>,
        }),
        helper.accessor('isActive', {
          header: 'Status',
          cell: (info) => <StatusBadge isActive={info.getValue()} />,
        }),
        helper.accessor('updatedAt', {
          header: 'Last updated (NZ time)',
          cell: (info) => <span className="text-slate-600">{formatDateTime(info.getValue())}</span>,
        }),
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
      ]),
    [busy, onEdit, onSetActive],
  )
  const table = useTable({ features, columns, data: sites, getRowId: (site) => site.id })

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
