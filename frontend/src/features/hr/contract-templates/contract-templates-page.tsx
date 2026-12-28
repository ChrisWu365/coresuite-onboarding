import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { FileSignature, Plus } from 'lucide-react'
import { useState } from 'react'
import { contractTemplatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { listContractTemplates, type ContractTemplate } from '@/api/contract-templates-list-api'
import { UploadTemplateSheet } from './upload-template-sheet'
import { Loading } from '@/components/ui/loading'

export function ContractTemplatesPage() {
  const [uploading, setUploading] = useState(false)
  const canManage = useCan('contract_templates.manage')
  const templates = useQuery({ queryKey: contractTemplatesQueryKey, queryFn: listContractTemplates })

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Contract templates"
        actions={
          canManage && (
            <Button onClick={() => setUploading(true)}>
              <Plus className="size-4" />
              Upload template
            </Button>
          )
        }
      />

      <Card>
        {templates.isPending && <Loading>Loading contract templates…</Loading>}
        {templates.isError && <LoadError message="Could not load the contract templates." onRetry={() => void templates.refetch()} />}
        {templates.data?.length === 0 && (
          <EmptyState
            icon={FileSignature}
            title="No contract templates yet."
            action={
              <>
                {canManage && (
                  <Button onClick={() => setUploading(true)}>
                    <Plus className="size-4" />
                    Upload the first one
                  </Button>
                )}
                <SampleDownload kind="contract-template" />
              </>
            }
          />
        )}
        {!!templates.data?.length && <TemplatesTable templates={templates.data} />}
      </Card>

      {!!templates.data?.length && (
        <div className="flex flex-wrap items-start gap-x-3 gap-y-2 text-[13px] text-muted-foreground">
          <p className="py-1.5">New candidates get the template chosen when they are invited.</p>
          <SampleDownload kind="contract-template" />
        </div>
      )}

      {uploading && <UploadTemplateSheet onClose={() => setUploading(false)} />}
    </div>
  )
}

function TemplatesTable({ templates }: Readonly<{ templates: ContractTemplate[] }>) {
  const navigate = useNavigate()
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Title</TableHead>
          <TableHead>Latest version</TableHead>
          <TableHead>Published</TableHead>
          <TableHead>Status</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {templates.map((template) => (
          <ClickableRow key={template.id} onOpen={() => void navigate({ to: '/app/contracts/$templateId', params: { templateId: template.id } })}>
            <TableCell>
              <Link
                to="/app/contracts/$templateId"
                params={{ templateId: template.id }}
                className="font-medium text-foreground hover:text-accent"
              >
                {template.title}
              </Link>
            </TableCell>
            <TableCell>v{template.latestVersion}</TableCell>
            <TableCell>{formatDateTime(template.latestPublishedAt)}</TableCell>
            <TableCell>
              <StatusBadge kind="activation" status={template.isActive ? 'Active' : 'Inactive'} />
            </TableCell>
          </ClickableRow>
        ))}
      </TableBody>
    </Table>
  )
}
