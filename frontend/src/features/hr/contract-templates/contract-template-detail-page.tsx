import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft, Upload } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { contractTemplateDetailKey, contractTemplatesQueryKey } from '@/api/query-keys'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/features/hr/shared/load-error'
import { ContractTemplateActiveBadge } from './contract-template-active-badge'
import { ContractTemplateVersions } from './contract-template-versions'
import { getContractTemplate, setContractTemplateActive } from './contract-templates-api'
import { UploadTemplateSheet } from './upload-template-sheet'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function ContractTemplateDetailPage({ templateId }: Readonly<{ templateId: string }>) {
  const queryClient = useQueryClient()
  const [uploading, setUploading] = useState(false)
  const detail = useQuery({ queryKey: contractTemplateDetailKey(templateId), queryFn: () => getContractTemplate(templateId) })
  const toggle = useMutation({
    mutationFn: (isActive: boolean) => setContractTemplateActive(templateId, isActive),
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: contractTemplateDetailKey(templateId) }),
        queryClient.invalidateQueries({ queryKey: contractTemplatesQueryKey }),
      ]),
  })
  const notFound = detail.error instanceof ApiFieldError && detail.error.status === 404
  const template = detail.data?.template

  return (
    <div className="flex flex-col gap-6">
      {template?.isActive && (
        <HeaderAction>
          <Button onClick={() => setUploading(true)}>
            <Upload className="size-4" />
            Upload new version
          </Button>
        </HeaderAction>
      )}
      <Link to="/contracts" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to contract templates
      </Link>
      {detail.isPending && <p className={messageClass}>Loading…</p>}
      {detail.isError && !detail.data && (
        <LoadError
          message={notFound ? 'Contract template not found' : 'Could not load the contract template.'}
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      )}
      {template && detail.data && (
        <>
          <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
            <div className="flex flex-wrap items-center gap-3">
              <h1 className="text-lg font-semibold">{template.title}</h1>
              <ContractTemplateActiveBadge isActive={template.isActive} />
              <Button
                className="ml-auto"
                variant="outline"
                size="sm"
                disabled={toggle.isPending}
                onClick={() => toggle.mutate(!template.isActive)}
              >
                {template.isActive ? 'Deactivate' : 'Reactivate'}
              </Button>
            </div>
            {!template.isActive && (
              <p className="text-sm text-slate-600">An inactive template accepts no new version. Reactivate it to upload one.</p>
            )}
            {toggle.isError && (
              <p role="alert" className="text-sm text-rose-700">
                {errorMessage(toggle.error)}
              </p>
            )}
          </section>
          <ContractTemplateVersions versions={detail.data.versions} />
          {uploading && (
            <UploadTemplateSheet
              templateId={templateId}
              nextVersion={Number(template.latestVersion) + 1}
              onClose={() => setUploading(false)}
            />
          )}
        </>
      )}
    </div>
  )
}
