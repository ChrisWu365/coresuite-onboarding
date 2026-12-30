import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Upload, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError } from '@/api/api-field-error'
import { hsDocumentDetailKey, hsDocumentsQueryKey, setupStatusKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { LoadError } from '@/components/ui/load-error'
import { StatTile } from '@/components/ui/stat-tile'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { useActivationToggle } from '@/features/hr/shared/use-activation-toggle'
import { AssignHsDocumentDialog } from './assign-hs-document-dialog'
import { HsDocumentSheet } from './hs-document-sheet'
import { getHsDocument, setHsDocumentActive } from './hs-documents-api'
import { HsQuizView } from './hs-quiz-view'
import { VersionHistory } from './version-history'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/app/hs-documents" className="text-accent hover:underline">
    H&amp;S documents
  </Link>
)

export function HsDocumentDetailPage({ hsDocumentId }: Readonly<{ hsDocumentId: string }>) {
  const queryClient = useQueryClient()
  const [publishing, setPublishing] = useState(false)
  const [assigning, setAssigning] = useState(false)
  // AC-55.11: publishing and (de)activating reach the whole company; assigning to own people does not.
  const holdsManage = useCan('hs.manage')
  const canManage = !useSiteLimited() && holdsManage
  // The assign dialog also lists the employees to choose from.
  const canAssign = useCan('hs.manage', 'employees.read')
  const detail = useQuery({ queryKey: hsDocumentDetailKey(hsDocumentId), queryFn: () => getHsDocument(hsDocumentId) })
  const notFound = detail.error instanceof ApiFieldError && detail.error.status === 404
  const document = detail.data?.document
  const activation = useActivationToggle({
    name: document?.title ?? '',
    isActive: document?.isActive ?? false,
    refresh: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: hsDocumentDetailKey(hsDocumentId) }),
        queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey }),
        queryClient.invalidateQueries({ queryKey: setupStatusKey }),
      ]),
    reactivate: () => setHsDocumentActive(hsDocumentId, true),
    confirm: {
      description: 'It can no longer be assigned and accepts no new version. Existing acknowledgements stay.',
      deactivate: () => setHsDocumentActive(hsDocumentId, false),
    },
  })
  // The newest version is first; its quiz is the one shown and the one a new version starts from.
  const current = detail.data?.versions.find((v) => Number(v.version) === Number(document?.currentVersion)) ?? detail.data?.versions[0]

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
                {canManage && activation.button}
                {canAssign && (
                  <Button variant="secondary" disabled={!document.isActive} onClick={() => setAssigning(true)}>
                    <UserPlus className="size-4" />
                    Assign
                  </Button>
                )}
                {canManage && document.isActive && (
                  <Button onClick={() => setPublishing(true)}>
                    <Upload className="size-4" />
                    Publish new version
                  </Button>
                )}
              </>
            }
          />
          {activation.extras}
          <div className="grid grid-cols-[repeat(auto-fit,minmax(180px,1fr))] gap-3">
            <StatTile label="Current version" value={`v${document.currentVersion}`} />
            <StatTile label="Mandatory" value={document.isMandatory ? 'Yes' : 'No'} />
            <StatTile label="Pending" value={document.pendingCount} tone={Number(document.pendingCount) > 0 ? 'warning' : undefined} />
            <StatTile label="Acknowledged" value={document.acknowledgedCount} />
          </div>
          {document.description && (
            <Card aria-label="Description">
              <CardHeader title="Description" />
              <p className="px-5 py-4 text-body">{document.description}</p>
            </Card>
          )}
          <HsQuizView version={document.currentVersion} quiz={current?.quiz ?? null} />
          <VersionHistory versions={detail.data.versions} />
          {assigning && (
            <AssignHsDocumentDialog hsDocumentId={hsDocumentId} title={document.title} onClose={() => setAssigning(false)} />
          )}
          {publishing && (
            <HsDocumentSheet
              mode="publish"
              hsDocumentId={hsDocumentId}
              nextVersion={Number(document.currentVersion) + 1}
              isMandatory={document.isMandatory}
              currentQuiz={current?.quiz ?? null}
              onClose={() => setPublishing(false)}
            />
          )}
        </>
      )}
    </div>
  )
}
