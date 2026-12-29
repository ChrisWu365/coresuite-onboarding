import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Badge, type Tone } from '@/components/ui/badge'
import { Card } from '@/components/ui/card'
import { StatusTabs } from '@/components/ui/status-tabs'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDate } from '@/features/hr/shared/format-date-time'
import type { ImportPreview, ImportRow } from './employee-import-api'
import { columnLabels, createsSite, inFilter, type RowFilter } from './preview-format'

const outcomes: Record<ImportRow['outcome'], readonly [string, Tone]> = {
  Import: ['Import', 'success'],
  Error: ['Fix', 'danger'],
  AlreadyEmployed: ['Already in CoreSuite', 'neutral'],
  FormerEmployee: ['Former employee', 'neutral'],
}

function Problems({ row }: Readonly<{ row: ImportRow }>) {
  return row.problems.map((problem) => (
    <span key={`${problem.column}-${problem.message}`} className={`mt-1 block text-[13px] ${problem.isWarning ? 'text-warning' : 'text-danger'}`}>
      <strong>
        {problem.isWarning && 'Check: '}
        {problem.column && `${columnLabels[problem.column]}: `}
      </strong>
      {problem.message}
    </span>
  ))
}

function Row({ row, newSite }: Readonly<{ row: ImportRow; newSite: boolean }>) {
  const canOpenEmployee = useCan('employees.read')
  const [label, tone] = outcomes[row.outcome]
  return (
    <TableRow className="align-top">
      <TableCell className="align-top tabular-nums">{Number(row.rowNumber)}</TableCell>
      <TableCell className="align-top">
        <Badge tone={tone}>{label}</Badge>
      </TableCell>
      <TableCell className="min-w-72 align-top whitespace-normal text-foreground">
        <span className="font-medium">{row.fullName}</span>
        <span className="block text-[13px] text-muted-foreground">{row.email}</span>
        <Problems row={row} />
        {row.outcome === 'FormerEmployee' && row.problems.length === 0 && (
          <span className="mt-1 block text-[13px] text-body">Invite them as a candidate if they come back.</span>
        )}
        {row.existingEmployeeId && canOpenEmployee && (
          <Link to="/app/employees/$employeeId" params={{ employeeId: row.existingEmployeeId }} className="block text-[13px] font-medium text-accent hover:underline">
            Open employee
          </Link>
        )}
      </TableCell>
      <TableCell className="align-top">{row.positionTitle ?? <EmptyCell />}</TableCell>
      <TableCell className="align-top">{row.startDate ? formatDate(row.startDate) : <EmptyCell />}</TableCell>
      <TableCell className="align-top">
        {row.siteName ?? 'None'}
        {newSite && <span className="ml-1.5 rounded bg-info-soft px-1.5 text-xs font-medium text-info">New</span>}
        {row.siteStartDate && <span className="block text-[13px] text-muted-foreground">{`from ${formatDate(row.siteStartDate)}`}</span>}
      </TableCell>
    </TableRow>
  )
}

/** Every row of the file with what happens to it (at most 500, so no paging), filtered by group. */
export function ImportRowsTable({ preview }: Readonly<{ preview: ImportPreview }>) {
  const [chosen, setChosen] = useState<RowFilter>(Number(preview.withErrors) > 0 ? 'fix' : 'all')
  const tab = (key: RowFilter, label: string) => ({ key, label, count: preview.rows.filter((row) => inFilter[key](row)).length })
  const rows = preview.rows.filter((row) => inFilter[chosen](row))
  const tabs = [tab('all', 'All'), tab('in', 'To import'), { ...tab('fix', 'To fix'), tone: 'danger' as const }, tab('skip', 'Skipped')]
  return (
    <Card aria-label="Rows of the file">
      <div className="border-b border-border px-4">
        <StatusTabs label="Row filter" tabs={tabs} value={chosen} onChange={(key) => setChosen(key as RowFilter)} />
      </div>
      {rows.length === 0 ? (
        <p className="px-6 py-8 text-center text-sm text-muted-foreground">No rows in this group.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              {['Row', 'Result', 'Name', 'Position', 'Start date', 'Site'].map((heading) => (
                <TableHead key={heading}>{heading}</TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row) => (
              <Row key={row.rowNumber} row={row} newSite={createsSite(row, preview.newSites)} />
            ))}
          </TableBody>
        </Table>
      )}
    </Card>
  )
}
