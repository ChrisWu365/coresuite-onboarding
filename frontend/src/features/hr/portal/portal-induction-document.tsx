import { useCallback, useState } from 'react'
import { Button } from '@/components/ui/button'
import { DownloadButton } from './download-button'
import { inductionErrorMessage } from './induction-errors'
import { PdfViewer } from './pdf-viewer'
import { PortalApiError, type PortalBlock } from './portal-api'
import { confirmRead, downloadInductionPdf, type InductionItem } from './portal-induction-api'
import { InductionQuiz } from './portal-induction-quiz'

/** AC-16.4: "I have read this document" for a version without a quiz. */
function ReadConfirm({ token, item, enabled, onDone, onBlock }: Readonly<{ token: string; item: InductionItem; enabled: boolean; onDone: () => void; onBlock: (block: PortalBlock) => void }>) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()

  async function confirm() {
    setPending(true)
    setError(undefined)
    try {
      await confirmRead(token, item.versionId)
      onDone()
    } catch (caught) {
      if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
      else setError(inductionErrorMessage(caught, 'We could not save that. Please try again.'))
      setPending(false)
    }
  }

  return (
    <div className="flex flex-col gap-2">
      {!enabled && <p className="text-sm text-slate-600">Scroll to the end of the document to continue.</p>}
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      <div>
        <Button type="button" disabled={!enabled || pending} onClick={() => void confirm()}>
          {pending ? 'Saving…' : 'I have read this document'}
        </Button>
      </div>
    </div>
  )
}

/** AC-16.1: one locked document rendered in the page with its download; the quiz (or the read button) unlocks at the end of it. */
export function InductionDocument({
  token,
  item,
  onCompleted,
  onBlock,
}: Readonly<{ token: string; item: InductionItem; onCompleted: (versionId: string) => void; onBlock: (block: PortalBlock) => void }>) {
  const [reachedEnd, setReachedEnd] = useState(false)
  const load = useCallback(() => downloadInductionPdf(token, item.versionId), [token, item.versionId])
  const markEnd = useCallback(() => setReachedEnd(true), [])
  const done = () => onCompleted(item.versionId)

  return (
    <section aria-label={item.title} className="flex flex-col gap-3 rounded-lg border border-slate-200/80 p-3 sm:p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-base font-semibold">
          {item.title} <span className="font-normal text-slate-500">version {Number(item.version)}</span>
        </h2>
        {item.completed && <span className="inline-flex rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-xs font-medium text-emerald-700">Completed</span>}
      </div>
      <PdfViewer load={load} label={item.title} noun="document" hint="Download it below" onBlock={onBlock} onReachedEnd={markEnd} />
      <DownloadButton
        variant="secondary"
        fetchBlob={load}
        fileName={`${item.title}.pdf`}
        label="Download document"
        errorText="Could not download the document. Please try again."
      />
      {!item.completed &&
        (item.hasQuiz ? (
          <InductionQuiz token={token} item={item} enabled={reachedEnd} onPassed={done} onBlock={onBlock} />
        ) : (
          <ReadConfirm token={token} item={item} enabled={reachedEnd} onDone={done} onBlock={onBlock} />
        ))}
    </section>
  )
}
