import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { FileSignature, Plus } from 'lucide-react'
import { useState } from 'react'
import { contractTemplatesQueryKey } from '@/api/query-keys'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/features/hr/shared/load-error'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { ContractTemplateActiveBadge } from './contract-template-active-badge'
import { listContractTemplates, type ContractTemplate } from '@/api/contract-templates-list-api'
import { UploadTemplateSheet } from './upload-template-sheet'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function ContractTemplatesPage() {
  const [uploading, setUploading] = useState(false)
  const templates = useQuery({ queryKey: contractTemplatesQueryKey, queryFn: listContractTemplates })

  return (
    <div className="flex flex-col gap-6">
      <HeaderAction>
        <Button onClick={() => setUploading(true)}>
          <Plus className="size-4" />
          Upload template
        </Button>
      </HeaderAction>

      <h1 className="text-lg font-semibold">Contract templates</h1>

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        {templates.isPending && <p className={messageClass}>Loading contract templates…</p>}
        {templates.isError && <LoadError message="Could not load the contract templates." onRetry={() => void templates.refetch()} />}
        {templates.data?.length === 0 && (
          <div className="flex flex-col items-center gap-3 p-12 text-center">
            <FileSignature className="size-5 text-slate-400" />
            <p className="text-sm font-medium">No contract templates yet.</p>
            <Button onClick={() => setUploading(true)}>
              <Plus className="size-4" />
              Upload the first one
            </Button>
            <SampleDownload kind="contract-template" />
          </div>
        )}
        {!!templates.data?.length && <TemplatesTable templates={templates.data} />}
      </section>

      {uploading && <UploadTemplateSheet onClose={() => setUploading(false)} />}
    </div>
  )
}

function TemplatesTable({ templates }: Readonly<{ templates: ContractTemplate[] }>) {
  return (
    <table className="w-full text-sm">
      <thead>
        <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
          <th className="px-4 py-2">Title</th>
          <th className="px-4 py-2">Latest version</th>
          <th className="px-4 py-2">Published</th>
          <th className="px-4 py-2">Status</th>
        </tr>
      </thead>
      <tbody>
        {templates.map((template) => (
          <tr key={template.id} className="border-b border-slate-100 last:border-0">
            <td className="px-4 py-2">
              <Link to="/contracts/$templateId" params={{ templateId: template.id }} className="text-indigo-600">
                {template.title}
              </Link>
            </td>
            <td className="px-4 py-2">v{template.latestVersion}</td>
            <td className="px-4 py-2">{formatDateTime(template.latestPublishedAt)}</td>
            <td className="px-4 py-2">
              <ContractTemplateActiveBadge isActive={template.isActive} />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
