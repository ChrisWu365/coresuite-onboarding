import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Upload } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { contractTemplateDetailKey, contractTemplatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { ContractTemplateVersions } from './contract-template-versions'
import { getContractTemplate, setContractTemplateActive } from './contract-templates-api'
import { UploadTemplateSheet } from './upload-template-sheet'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/contracts" className="text-accent hover:underline">
    Contract templates
  </Link>
)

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
              template.isActive && (
                <Button onClick={() => setUploading(true)}>
                  <Upload className="size-4" />
                  Upload new version
                </Button>
              )
            }
          />
          <Card>
            <CardHeader
              title="Status"
              actions={
                <Button variant="secondary" size="sm" disabled={toggle.isPending} onClick={() => toggle.mutate(!template.isActive)}>
                  {template.isActive ? 'Deactivate' : 'Reactivate'}
                </Button>
              }
            />
            {(!template.isActive || toggle.isError) && (
              <CardContent className="flex flex-col gap-2">
                {!template.isActive && (
                  <p className="text-sm text-body">An inactive template accepts no new version. Reactivate it to upload one.</p>
                )}
                {toggle.isError && (
                  <p role="alert" className="text-sm text-danger">
                    {errorMessage(toggle.error)}
                  </p>
                )}
              </CardContent>
            )}
          </Card>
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
