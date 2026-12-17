import { Download } from 'lucide-react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { LatestTag } from '@/features/hr/shared/latest-tag'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import type { ContractTemplateDetail } from './contract-templates-api'

/** Every published version, newest first, each with its original `.docx` download. */
export function ContractTemplateVersions({ versions }: Readonly<{ versions: ContractTemplateDetail['versions'] }>) {
  const { downloading, error, download } = useDocumentDownload()
  // Until slice 40 sorts files by kind, any file is read through the document content endpoint, which needs `sensitive_data.read`. Template files will then need only `contract_templates.read`.
  const canDownload = useCan('sensitive_data.read')

  return (
    <Card aria-label="Version history">
      <CardHeader
        title="Version history"
        actions={
          <span className="text-[13px] text-muted-foreground">
            {versions.length} {versions.length === 1 ? 'version' : 'versions'}
          </span>
        }
      />
      <Table>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            <TableHead>Version</TableHead>
            <TableHead>File</TableHead>
            <TableHead>Published</TableHead>
            <TableHead>Published by</TableHead>
            {canDownload && (
              <TableHead>
                <span className="sr-only">Download</span>
              </TableHead>
            )}
          </TableRow>
        </TableHeader>
        <TableBody>
          {versions.map(({ version, fileName, documentId, publishedAt, publishedBy, isLatest }) => (
            <TableRow key={version}>
              <TableCell>
                v{version}
                {isLatest && <LatestTag />}
              </TableCell>
              <TableCell className="break-all whitespace-normal">{fileName}</TableCell>
              <TableCell>{formatDateTime(publishedAt)}</TableCell>
              <TableCell className="break-all whitespace-normal">{publishedBy}</TableCell>
              {canDownload && (
                <TableCell className="text-right">
                  <Button
                    variant="ghost"
                    size="sm"
                    disabled={downloading === documentId}
                    aria-label={`Download version ${version}`}
                    onClick={() => void download({ id: documentId, originalFileName: fileName })}
                  >
                    <Download className="size-4" />
                    {downloading === documentId ? 'Downloading…' : 'Download'}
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
