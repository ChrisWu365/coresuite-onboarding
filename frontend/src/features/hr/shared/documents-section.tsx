import { Download } from 'lucide-react'
import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { documentTypeLabel } from './document-types'
import { NoAccessLabel, useCanDownloadType } from './file-access'
import { formatDateTime } from './format-date-time'
import { useDocumentDownload } from './use-document-download'

type ApiDocument = components['schemas']['DocumentResponse']

export function formatSize(bytes: number | string): string {
  const size = Number(bytes)
  if (size < 1024) return `${size} B`
  if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`
  if (size < 1024 * 1024 * 1024) return `${(size / (1024 * 1024)).toFixed(1)} MB`
  return `${(size / (1024 * 1024 * 1024)).toFixed(1)} GB`
}

type SectionProps = Readonly<{ documents: ApiDocument[]; children?: ReactNode }>

/** The documents table with downloads; `children` is the upload form, when the record accepts one. */
export function DocumentsSection({ documents, children }: SectionProps) {
  const { downloading, error, download } = useDocumentDownload()
  const canDownload = useCanDownloadType()

  return (
    <Card>
      <CardHeader title="Documents" />
      {documents.length === 0 ? (
        <EmptyState title="No documents uploaded." />
      ) : (
        <Table>
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead>Type</TableHead>
              <TableHead>File</TableHead>
              <TableHead>Size</TableHead>
              <TableHead>Uploaded</TableHead>
              <TableHead>
                <span className="sr-only">Download</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <TableCell>{documentTypeLabel(document.documentTypeId)}</TableCell>
                <TableCell className="break-all whitespace-normal">{document.originalFileName}</TableCell>
                <TableCell>{formatSize(document.sizeBytes)}</TableCell>
                <TableCell>{formatDateTime(document.updatedAt)}</TableCell>
                <TableCell className="text-right">
                  {canDownload(document.documentTypeId) ? (
                    <Button
                      variant="ghost"
                      size="sm"
                      disabled={downloading === document.id}
                      aria-label={`Download ${document.originalFileName}`}
                      onClick={() => void download(document)}
                    >
                      <Download className="size-4" />
                      {downloading === document.id ? 'Downloading…' : 'Download'}
                    </Button>
                  ) : (
                    <NoAccessLabel />
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {error && (
        <CardContent>
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        </CardContent>
      )}
      {children && <CardContent className="empty:hidden">{children}</CardContent>}
    </Card>
  )
}
