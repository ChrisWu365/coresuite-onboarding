import { useQuery } from '@tanstack/react-query'
import { Trash2 } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { deletionReasons } from './deletion-text'
import { deletedCompaniesKey, listDeletedCompanies, type DeletedTenant } from './platform-api'

const number = (value: number | string) => Number(value).toLocaleString('en-NZ')

// The server names the tables (`hr.sensitive_views`); the schema means nothing to a reader.
function kindText(name: string) {
  if (name.endsWith('AspNetUsers')) return 'Accounts'
  const words = name.slice(name.indexOf('.') + 1).replaceAll('_', ' ')
  return words.charAt(0).toUpperCase() + words.slice(1)
}

function DeletedRow({ entry }: Readonly<{ entry: DeletedTenant }>) {
  const rows = entry.rowCounts.reduce((sum, kind) => sum + Number(kind.count), 0)
  const left = Number(entry.filesLeft)
  return (
    <TableRow>
      <TableCell className="whitespace-normal break-all">{entry.tenantId}</TableCell>
      <TableCell className="whitespace-normal">{deletionReasons[entry.reason]}</TableCell>
      <TableCell>{formatNzDate(entry.requestedAt)}</TableCell>
      <TableCell>{formatNzDate(entry.deletedAt)}</TableCell>
      <TableCell className="whitespace-normal">
        <details>
          <summary className="cursor-pointer">
            {number(rows)} rows, {number(entry.fileCount)} files
          </summary>
          <p className="pt-1.5 text-xs text-muted-foreground [overflow-wrap:anywhere]">
            {entry.rowCounts.map((kind) => `${kindText(kind.name)} ${number(kind.count)}`).join(', ')}. Deleted by account {entry.requestedBy}.
          </p>
        </details>
        {left > 0 && (
          <div className="mt-1 flex flex-col items-start gap-1">
            <Badge tone="warning">
              {number(left)} {left === 1 ? 'file' : 'files'} left
            </Badge>
            <span className="text-xs text-muted-foreground">They are tried again every few minutes.</span>
          </div>
        )}
      </TableCell>
    </TableRow>
  )
}

function DeletedTable({ entries }: Readonly<{ entries: DeletedTenant[] }>) {
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Company id</TableHead>
          <TableHead>Reason</TableHead>
          <TableHead>Asked for</TableHead>
          <TableHead>Deleted</TableHead>
          <TableHead>What</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {entries.map((entry) => (
          <DeletedRow key={entry.id} entry={entry} />
        ))}
      </TableBody>
    </Table>
  )
}

// AC-60.19: also shown while nothing was deleted yet, because it matters before the first deletion.
function NotReached() {
  return (
    <div className="border-t border-border px-5 py-4">
      <p className="mb-1.5 font-semibold text-foreground">What a deletion does not reach</p>
      <ul className="flex list-disc flex-col gap-1 pl-5 text-body">
        <li>Backups made before it. They are encrypted and are removed after about 6 months. A company from a restored backup is deleted again.</li>
        <li>Emails that were already sent, some with signed agreements.</li>
        <li>Technical logs with ids: 7 days, or until they are full.</li>
        <li>Parts of uploads that broke off. No record says whose they are.</li>
      </ul>
    </div>
  )
}

/** AC-60.18, AC-60.19: the proofs of deleted companies; ids and numbers only. */
export function DeletedCompaniesCard() {
  const deleted = useQuery({ queryKey: deletedCompaniesKey, queryFn: listDeletedCompanies })
  const entries = deleted.data
  return (
    <Card>
      <CardHeader title="Deleted companies" actions={<span className="text-[13px] text-muted-foreground">Nobody can change or delete this list.</span>} />
      {deleted.isPending && <Loading>Loading deleted companies…</Loading>}
      {deleted.isError && <LoadError message="The deleted companies could not be loaded." onRetry={() => void deleted.refetch()} />}
      {entries?.length === 0 && <EmptyState icon={Trash2} title="No deleted companies" description="A company appears here once its data was deleted." />}
      {entries && entries.length > 0 && <DeletedTable entries={entries} />}
      {entries && <NotReached />}
    </Card>
  )
}
