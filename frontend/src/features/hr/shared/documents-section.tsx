import { Download } from 'lucide-react'
import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { documentTypeLabel } from './document-types'
import { formatDateTime } from './format-date-time'
import { useDocumentDownload } from './use-document-download'

type ApiDocument = components['schemas']['DocumentResponse']

export function formatSize(bytes: number | string): string {
  const size = Number(bytes)
  if (size < 1024) return `${size} B`
  if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`
  return `${(size / (1024 * 1024)).toFixed(1)} MB`
}

type SectionProps = Readonly<{ documents: ApiDocument[]; children?: ReactNode }>

/** The documents table with downloads; `children` is the upload form, when the record accepts one. */
export function DocumentsSection({ documents, children }: SectionProps) {
  const { downloading, error, download } = useDocumentDownload()
  // A personal document opens with the permission for personal details (until slice 40 withholds the rest).
  const canDownload = useCan('sensitive_data.read')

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
              {canDownload && (
                <TableHead>
                  <span className="sr-only">Download</span>
                </TableHead>
              )}
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <TableCell>{documentTypeLabel(document.documentTypeId)}</TableCell>
                <TableCell className="break-all whitespace-normal">{document.originalFileName}</TableCell>
                <TableCell>{formatSize(document.sizeBytes)}</TableCell>
                <TableCell>{formatDateTime(document.updatedAt)}</TableCell>
                {canDownload && (
                  <TableCell className="text-right">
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
                  </TableCell>
                )}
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
