import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft, Upload, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { LoadError } from '@/features/hr/shared/load-error'
import { HsActiveBadge } from './hs-active-badge'
import { AssignHsDocumentDialog } from './assign-hs-document-dialog'
import { getHsDocument, setHsDocumentActive } from './hs-documents-api'
import { PublishVersionDialog } from './publish-version-dialog'
import { VersionHistory } from './version-history'

const messageClass = 'p-12 text-center text-sm text-slate-600'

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
      <Link to="/hs-documents" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to H&amp;S documents
      </Link>
      {detail.isPending && <p className={messageClass}>Loading…</p>}
      {detail.isError && !detail.data && (
        <LoadError
          message={notFound ? 'H&S document not found' : 'Could not load the H&S document.'}
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      )}
      {document && detail.data && (
        <>
          <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
            <div className="flex flex-wrap items-center gap-3">
              <h1 className="text-lg font-semibold">{document.title}</h1>
              <HsActiveBadge isActive={document.isActive} />
              <div className="ml-auto flex items-center gap-2">
                <Button variant="outline" size="sm" disabled={toggle.isPending} onClick={() => toggle.mutate(!document.isActive)}>
                  {document.isActive ? 'Deactivate' : 'Reactivate'}
                </Button>
                <Button variant="outline" size="sm" disabled={!document.isActive} onClick={() => setAssigning(true)}>
                  <UserPlus className="size-4" />
                  Assign
                </Button>
                {document.isActive && (
                  <Button size="sm" onClick={() => setPublishing(true)}>
                    <Upload className="size-4" />
                    Publish new version
                  </Button>
                )}
              </div>
            </div>
            {toggle.isError && (
              <p role="alert" className="text-sm text-rose-700">
                {errorMessage(toggle.error)}
              </p>
            )}
            <dl className="grid gap-4 sm:grid-cols-2">
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Description</dt>
                <dd className="text-sm break-words">{document.description || <span className="text-slate-400">Not provided</span>}</dd>
              </div>
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Mandatory</dt>
                <dd className="text-sm">{document.isMandatory ? 'Yes' : 'No'}</dd>
              </div>
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Pending (current version)</dt>
                <dd className="text-sm">{document.pendingCount}</dd>
              </div>
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Acknowledged (current version)</dt>
                <dd className="text-sm">{document.acknowledgedCount}</dd>
              </div>
            </dl>
          </section>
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
