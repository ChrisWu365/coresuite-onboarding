import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Plus, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { listHsDocuments, type HsDocument } from './hs-documents-api'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { UploadHsDocumentDialog } from './upload-hs-document-dialog'
import { Loading } from '@/components/ui/loading'

export function HsDocumentsPage() {
  const [uploading, setUploading] = useState(false)
  const documents = useQuery({ queryKey: hsDocumentsQueryKey, queryFn: listHsDocuments })

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="H&amp;S documents"
        actions={
          <Button onClick={() => setUploading(true)}>
            <Plus className="size-4" />
            Upload H&amp;S document
          </Button>
        }
      />

      <Card>
        {documents.isPending && <Loading>Loading H&amp;S documents…</Loading>}
        {documents.isError && (
          <LoadError message="Could not load the H&S documents." onRetry={() => void documents.refetch()} />
        )}
        {documents.data?.length === 0 && (
          <EmptyState
            icon={ShieldCheck}
            title="No H&amp;S documents yet."
            action={
              <>
                <Button onClick={() => setUploading(true)}>
                  <Plus className="size-4" />
                  Upload the first one
                </Button>
                <SampleDownload kind="hs-document" />
              </>
            }
          />
        )}
        {!!documents.data?.length && <DocumentsTable documents={documents.data} />}
      </Card>

      {uploading && <UploadHsDocumentDialog onClose={() => setUploading(false)} />}
    </div>
  )
}

function DocumentsTable({ documents }: Readonly<{ documents: HsDocument[] }>) {
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Title</TableHead>
          <TableHead>Current version</TableHead>
          <TableHead>Mandatory</TableHead>
          <TableHead>Status</TableHead>
          <TableHead>Pending</TableHead>
          <TableHead>Acknowledged</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {documents.map((document) => (
          <TableRow key={document.id}>
            <TableCell>
              <Link to="/hs-documents/$hsDocumentId" params={{ hsDocumentId: document.id }} className="font-medium text-foreground hover:text-accent">
                {document.title}
              </Link>
            </TableCell>
            <TableCell>v{document.currentVersion}</TableCell>
            <TableCell>{document.isMandatory ? 'Yes' : 'No'}</TableCell>
            <TableCell>
              <StatusBadge kind="activation" status={document.isActive ? 'Active' : 'Inactive'} />
            </TableCell>
            <TableCell>{document.pendingCount}</TableCell>
            <TableCell>{document.acknowledgedCount}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
