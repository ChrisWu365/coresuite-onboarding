import { Download } from 'lucide-react'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatSize } from '@/features/hr/shared/documents-section'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { filesText, type DataExport } from './data-export-api'

const notes: Record<DataExport['status'], string> = {
  Prepared: '',
  Running: 'Sending the file',
  Completed: '',
  Stopped: 'Cancelled, connection lost, too slow or access ended',
  Failed: 'Error on the server',
  NotStarted: 'The download never started',
}

function ExportRow({ entry }: Readonly<{ entry: DataExport }>) {
  const missing = Number(entry.missingFileCount ?? 0)
  const gaps = entry.status === 'Completed' && missing > 0
  const note = gaps ? `${filesText(missing)} missing` : notes[entry.status]
  return (
    <TableRow>
      <TableCell>{formatDateTime(entry.requestedAt)}</TableCell>
      <TableCell className="whitespace-normal break-all">{entry.requestedByEmail}</TableCell>
      <TableCell className="whitespace-normal">
        <div className="flex flex-col items-start gap-1">
          <StatusBadge kind="dataExport" status={gaps ? 'FilesMissing' : entry.status} />
          {note && <span className="text-xs text-muted-foreground">{note}</span>}
        </div>
      </TableCell>
      <TableCell>{entry.fileCount == null ? '–' : Number(entry.fileCount).toLocaleString('en-NZ')}</TableCell>
      <TableCell>{entry.sizeBytes == null ? '–' : formatSize(entry.sizeBytes)}</TableCell>
    </TableRow>
  )
}

type Props = Readonly<{ exports: DataExport[] | undefined; failed: boolean; onRetry: () => void }>

/** AC-51.13: who exported when, and how it ended. */
export function ExportHistory({ exports, failed, onRetry }: Props) {
  return (
    <Card>
      <CardHeader title="Exports" actions={<span className="text-[13px] text-muted-foreground">Nobody can change or delete this list.</span>} />
      {!exports && !failed && <Loading>Loading exports…</Loading>}
      {!exports && failed && <LoadError message="The exports could not be loaded. Check your connection and try again." onRetry={onRetry} />}
      {exports?.length === 0 && (
        <EmptyState icon={Download} title="No exports yet" description="Exports of your company appear here, with who asked for them." />
      )}
      {exports && exports.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Asked for</TableHead>
              <TableHead>By</TableHead>
              <TableHead>Result</TableHead>
              <TableHead>Files</TableHead>
              <TableHead>Size</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {exports.map((entry) => (
              <ExportRow key={entry.id} entry={entry} />
            ))}
          </TableBody>
        </Table>
      )}
    </Card>
  )
}
