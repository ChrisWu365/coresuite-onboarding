import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Upload, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { AssignHsDocumentDialog } from './assign-hs-document-dialog'
import { getHsDocument, setHsDocumentActive } from './hs-documents-api'
import { PublishVersionDialog } from './publish-version-dialog'
import { VersionHistory } from './version-history'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/hs-documents" className="text-accent hover:underline">
    H&amp;S documents
  </Link>
)

export function HsDocumentDetailPage({ hsDocumentId }: Readonly<{ hsDocumentId: string }>) {
  const queryClient = useQueryClient()
  const [publishing, setPublishing] = useState(false)
  const [assigning, setAssigning] = useState(false)
  const detail = useQuery({ queryKey: hsDocumentDetailKey(hsDocumentId), queryFn: () => getHsDocument(hsDocumentId) })
  const toggle = useMutation({
    mutationFn: (isActive: boolean) => setHsDocumentActive(hsDocumentId, isActive),
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: hsDocumentDetailKey(hsDocumentId) }),
        queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey }),
      ]),
  })
  const notFound = detail.error instanceof ApiFieldError && detail.error.status === 404
  const document = detail.data?.document

  return (
    <div className="flex flex-col gap-6">
      {!(document && detail.data) && <PageHeader title="H&amp;S document" breadcrumb={[listCrumb]} />}
      {detail.isPending && <Loading />}
      {detail.isError && !detail.data && (
        <LoadError
          message={notFound ? 'H&S document not found' : 'Could not load the H&S document.'}
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      )}
      {document && detail.data && (
        <>
          <PageHeader
            title={document.title}
            breadcrumb={[listCrumb, <span key="current">{document.title}</span>]}
            meta={<StatusBadge kind="activation" status={document.isActive ? 'Active' : 'Inactive'} />}
            actions={
              <>
                <Button variant="secondary" disabled={toggle.isPending} onClick={() => toggle.mutate(!document.isActive)}>
                  {document.isActive ? 'Deactivate' : 'Reactivate'}
                </Button>
                <Button variant="secondary" disabled={!document.isActive} onClick={() => setAssigning(true)}>
                  <UserPlus className="size-4" />
                  Assign
                </Button>
                {document.isActive && (
                  <Button onClick={() => setPublishing(true)}>
                    <Upload className="size-4" />
                    Publish new version
                  </Button>
                )}
              </>
            }
          />
          {toggle.isError && (
            <p role="alert" className="text-sm text-danger">
              {errorMessage(toggle.error)}
            </p>
          )}
          <Card>
            <CardHeader title="Details" />
            <CardContent>
              <dl className="grid gap-4 sm:grid-cols-2">
                <Field label="Description">{document.description || undefined}</Field>
                <Field label="Mandatory">{document.isMandatory ? 'Yes' : 'No'}</Field>
                <Field label="Pending (current version)">{document.pendingCount}</Field>
                <Field label="Acknowledged (current version)">{document.acknowledgedCount}</Field>
              </dl>
            </CardContent>
          </Card>
          <VersionHistory versions={detail.data.versions} />
          {assigning && (
            <AssignHsDocumentDialog hsDocumentId={hsDocumentId} title={document.title} onClose={() => setAssigning(false)} />
          )}
          {publishing && (
            <PublishVersionDialog
              hsDocumentId={hsDocumentId}
              nextVersion={Number(document.currentVersion) + 1}
              isMandatory={document.isMandatory}
              currentQuiz={detail.data.versions[0]?.quiz ?? null}
              onClose={() => setPublishing(false)}
            />
          )}
        </>
      )}
    </div>
  )
}
