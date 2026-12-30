import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Avatar } from '@/components/ui/avatar'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { SelectPageCell, SelectRowCell, type TableSelection } from '@/features/hr/shared/selection-cells'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { nextStep } from './candidate-rules'
import type { Candidate } from './candidates-api'

const features = tableFeatures({})
const helper = createColumnHelper<typeof features, Candidate>()

const columns = helper.columns([
  helper.accessor('fullName', {
    header: 'Name',
    cell: (info) => (
      <div className="flex items-center gap-2.5">
        <Avatar name={info.getValue()} />
        <span className="flex min-w-0 flex-col">
          <Link to="/app/candidates/$candidateId" params={{ candidateId: info.row.original.id }} className="font-medium text-foreground hover:underline">
            {info.getValue()}
          </Link>
          <span className="text-[13px] font-normal text-muted-foreground">{info.row.original.email}</span>
        </span>
      </div>
    ),
  }),
  helper.accessor('positionTitle', { header: 'Job role' }),
  helper.accessor('status', { header: 'Status', cell: (info) => <StatusBadge kind="candidate" status={info.getValue()} /> }),
  helper.display({
    id: 'nextStep',
    header: 'Next step',
    cell: (info) => {
      const { label, accent } = nextStep(info.row.original)
      return <span className={accent ? 'font-semibold text-accent' : 'text-muted-foreground'}>{label}</span>
    },
  }),
  helper.accessor('submittedAt', {
    header: 'Submitted',
    cell: (info) => {
      const value = info.getValue()
      return value ? <span className="tabular-nums">{formatNzDate(value)}</span> : <EmptyCell />
    },
  }),
  helper.accessor('createdAt', {
    header: 'Created',
    cell: (info) => <span className="tabular-nums">{formatNzDate(info.getValue())}</span>,
  }),
])

/** AC-62.1: only people who are ready to activate can be ticked. */
export const readyIds = (candidates: readonly Candidate[]) => candidates.filter((c) => c.status === 'ReadyForActivation').map((c) => c.id)

type Props = Readonly<{ candidates: Candidate[]; selection?: TableSelection }>

/** Rows keep the order the server sent (newest first); the name link opens the candidate. */
export function CandidatesTable({ candidates, selection }: Props) {
  const navigate = useNavigate()
  const table = useTable({ features, columns, data: candidates, getRowId: (candidate) => candidate.id })
  const tickable = readyIds(candidates)
  // A page with nobody ready has no checkboxes at all.
  const boxes = tickable.length > 0 ? selection : undefined

  return (
    <Table>
      <TableHeader>
        {table.getHeaderGroups().map((group) => (
          <TableRow key={group.id} className="hover:bg-transparent">
            {boxes && <SelectPageCell selection={boxes} pageIds={tickable} label="Select everyone on this page who is ready to activate" />}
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
          <ClickableRow key={row.id} onOpen={() => void navigate({ to: '/app/candidates/$candidateId', params: { candidateId: row.original.id } })}>
            {boxes &&
              (row.original.status === 'ReadyForActivation' ? (
                <SelectRowCell selection={boxes} id={row.original.id} name={row.original.fullName} />
              ) : (
                <TableCell className="w-11 p-0" />
              ))}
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
