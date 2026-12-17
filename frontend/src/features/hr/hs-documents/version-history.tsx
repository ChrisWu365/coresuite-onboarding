import { Download } from 'lucide-react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatSize } from '@/features/hr/shared/documents-section'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LatestTag } from '@/features/hr/shared/latest-tag'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { HsDocumentDetail } from './hs-documents-api'

/** Every published version, newest first, each with its source format, its quiz size and its own PDF download. */
export function VersionHistory({ versions }: Readonly<{ versions: HsDocumentDetail['versions'] }>) {
  const { downloading, error, download } = useDocumentDownload()
  // The PDF is read through the document content endpoint, which needs `sensitive_data.read` until slice 40 sorts files by kind.
  const canDownload = useCan('sensitive_data.read')
  const newest = Math.max(...versions.map((v) => Number(v.version)))

  return (
    <Card aria-label="Version history">
      <CardHeader title="Version history" />
      <Table>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            <TableHead>Version</TableHead>
            <TableHead>File</TableHead>
            <TableHead>Source</TableHead>
            <TableHead>Quiz</TableHead>
            <TableHead>Size</TableHead>
            <TableHead>Published</TableHead>
            {canDownload && (
              <TableHead>
                <span className="sr-only">Download</span>
              </TableHead>
            )}
          </TableRow>
        </TableHeader>
        <TableBody>
          {versions.map(({ version, document, publishedAt, sourceFormat, quiz }) => (
            <TableRow key={version}>
              <TableCell>
                v{version}
                {Number(version) === newest && <LatestTag />}
              </TableCell>
              <TableCell className="break-all whitespace-normal">{document.originalFileName}</TableCell>
              <TableCell>
                <Chip>{sourceFormat === 'Word' ? 'Word' : 'PDF'}</Chip>
              </TableCell>
              <TableCell className={quiz?.length ? undefined : 'text-muted-foreground'}>
                {quiz?.length ? `${quiz.length} ${quiz.length === 1 ? 'question' : 'questions'}` : 'No quiz'}
              </TableCell>
              <TableCell>{formatSize(document.sizeBytes)}</TableCell>
              <TableCell>{formatDateTime(publishedAt)}</TableCell>
              {canDownload && (
                <TableCell className="text-right">
                  <Button
                    variant="ghost"
                    size="sm"
                    disabled={downloading === document.id}
                    aria-label={`Download version ${version}`}
                    onClick={() => void download(document)}
                  >
                    <Download className="size-4" />
                    {downloading === document.id ? 'Downloading…' : 'Download'}
                  </Button>
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
      </Table>
      {error && (
        <CardContent>
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        </CardContent>
      )}
    </Card>
  )
}
