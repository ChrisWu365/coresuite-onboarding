import { cn } from 'cn'
import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { Plus, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { listHsDocuments } from '@/api/hs-documents-list-api'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { HsDocumentSheet } from './hs-document-sheet'
import type { HsDocument } from './hs-documents-api'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { Loading } from '@/components/ui/loading'

export function HsDocumentsPage() {
  const [uploading, setUploading] = useState(false)
  // AC-55.11: an H&S document reaches the whole company, so a limited member changes none.
  const holdsManage = useCan('hs.manage')
  const canManage = !useSiteLimited() && holdsManage
  const documents = useQuery({ queryKey: hsDocumentsQueryKey, queryFn: listHsDocuments })

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="H&amp;S documents"
        actions={
          canManage && (
            <Button onClick={() => setUploading(true)}>
              <Plus className="size-4" />
              Upload H&amp;S document
            </Button>
          )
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
                {canManage && (
                  <Button onClick={() => setUploading(true)}>
                    <Plus className="size-4" />
                    Upload the first one
                  </Button>
                )}
                <SampleDownload kind="hs-document" />
              </>
            }
          />
        )}
        {!!documents.data?.length && <DocumentsTable documents={documents.data} />}
      </Card>

      {!!documents.data?.length && <SampleDownload kind="hs-document" />}

      {uploading && <HsDocumentSheet mode="upload" onClose={() => setUploading(false)} />}
    </div>
  )
}

function DocumentsTable({ documents }: Readonly<{ documents: HsDocument[] }>) {
  const navigate = useNavigate()
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Title</TableHead>
          <TableHead>Current version</TableHead>
          <TableHead>Mandatory</TableHead>
          <TableHead>Status</TableHead>
          <TableHead className="text-right">Pending</TableHead>
          <TableHead className="text-right">Acknowledged</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {documents.map((document) => (
          <ClickableRow key={document.id} onOpen={() => void navigate({ to: '/app/hs-documents/$hsDocumentId', params: { hsDocumentId: document.id } })}>
            <TableCell>
              <Link to="/app/hs-documents/$hsDocumentId" params={{ hsDocumentId: document.id }} className="font-medium text-foreground hover:text-accent">
                {document.title}
              </Link>
            </TableCell>
            <TableCell>v{document.currentVersion}</TableCell>
            <TableCell>{document.isMandatory ? 'Yes' : 'No'}</TableCell>
            <TableCell>
              <StatusBadge kind="activation" status={document.isActive ? 'Active' : 'Inactive'} />
            </TableCell>
            <TableCell className={cn('text-right tabular-nums', Number(document.pendingCount) > 0 && 'font-semibold text-warning')}>
              {document.pendingCount}
            </TableCell>
            <TableCell className="text-right tabular-nums">{document.acknowledgedCount}</TableCell>
          </ClickableRow>
        ))}
      </TableBody>
    </Table>
  )
}
