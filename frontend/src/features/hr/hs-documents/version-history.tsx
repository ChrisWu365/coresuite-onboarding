import { Download } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatSize } from '@/features/hr/shared/documents-section'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { HsDocumentDetail } from './hs-documents-api'
import { HsQuizView } from './hs-quiz-view'

/** Every published version, newest first, each with its source format, its quiz and its own PDF download. */
export function VersionHistory({ versions }: Readonly<{ versions: HsDocumentDetail['versions'] }>) {
  const { downloading, error, download } = useDocumentDownload()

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
            <TableHead>
              <span className="sr-only">Download</span>
            </TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {versions.map(({ version, document, publishedAt, sourceFormat, quiz }) => (
            <TableRow key={version}>
              <TableCell>v{version}</TableCell>
              <TableCell className="break-all whitespace-normal">{document.originalFileName}</TableCell>
              <TableCell>
                <Badge>{sourceFormat === 'Word' ? 'Word' : 'PDF'}</Badge>
              </TableCell>
              <TableCell className="whitespace-normal">
                <HsQuizView quiz={quiz} />
              </TableCell>
              <TableCell>{formatSize(document.sizeBytes)}</TableCell>
              <TableCell>{formatDateTime(publishedAt)}</TableCell>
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
