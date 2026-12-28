import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Upload } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError } from '@/api/api-field-error'
import { contractTemplateDetailKey, contractTemplatesQueryKey, setupStatusKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Alert } from '@/components/ui/alert'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { useActivationToggle } from '@/features/hr/shared/use-activation-toggle'
import { ContractTemplateVersions } from './contract-template-versions'
import { getContractTemplate, setContractTemplateActive } from './contract-templates-api'
import { UploadTemplateSheet } from './upload-template-sheet'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/app/contracts" className="text-accent hover:underline">
    Contract templates
  </Link>
)

export function ContractTemplateDetailPage({ templateId }: Readonly<{ templateId: string }>) {
  const queryClient = useQueryClient()
  const [uploading, setUploading] = useState(false)
  const canManage = useCan('contract_templates.manage')
  const detail = useQuery({ queryKey: contractTemplateDetailKey(templateId), queryFn: () => getContractTemplate(templateId) })
  const notFound = detail.error instanceof ApiFieldError && detail.error.status === 404
  const template = detail.data?.template
  const activation = useActivationToggle({
    name: template?.title ?? '',
    isActive: template?.isActive ?? false,
    refresh: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: contractTemplateDetailKey(templateId) }),
        queryClient.invalidateQueries({ queryKey: contractTemplatesQueryKey }),
        queryClient.invalidateQueries({ queryKey: setupStatusKey }),
      ]),
    reactivate: () => setContractTemplateActive(templateId, true),
    confirm: {
      description: 'It can no longer be chosen for new candidates and accepts no new version. Candidates already invited keep their agreement.',
      deactivate: () => setContractTemplateActive(templateId, false),
    },
  })

  return (
    <div className="flex flex-col gap-6">
      {!(template && detail.data) && <PageHeader title="Contract template" breadcrumb={[listCrumb]} />}
      {detail.isPending && <Loading />}
      {detail.isError && !detail.data && (
        <LoadError
          message={notFound ? 'Contract template not found' : 'Could not load the contract template.'}
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      )}
      {template && detail.data && (
        <>
          <PageHeader
            title={template.title}
            breadcrumb={[listCrumb, <span key="current">{template.title}</span>]}
            meta={<StatusBadge kind="activation" status={template.isActive ? 'Active' : 'Inactive'} />}
            actions={
              canManage && (
                <>
                  {activation.button}
                  {template.isActive && (
                    <Button onClick={() => setUploading(true)}>
                      <Upload className="size-4" />
                      Upload new version
                    </Button>
                  )}
                </>
              )
            }
          />
          {activation.extras}
          {!canManage ? null : template.isActive ? (
            <Alert tone="info" title="Uploading a new version">
              A .docx of up to 10 MB with merge tags such as {'{{legal_full_name}}'}. Preview it with sample data before you publish.
            </Alert>
          ) : (
            <Alert tone="info" title="This template accepts no new version">
              Reactivate it to upload one.
            </Alert>
          )}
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
