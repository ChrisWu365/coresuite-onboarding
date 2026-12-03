import type { QueryKey } from '@tanstack/react-query'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { useCandidateAction } from '@/features/hr/shared/use-candidate-action'
import { canConvert, canDecide, canRegenerate, canStartReview } from './candidate-rules'
import { ConvertDialog } from './convert-dialog'
import {
  convertCandidate,
  decideCandidate,
  regenerateLink,
  reviewCandidate,
  type CandidateDetail,
  type CandidateLink,
} from './candidates-api'
import { ReasonDialog } from './reason-dialog'
import { RegenerateLinkDialog } from './regenerate-link-dialog'

type DialogName = 'request-changes' | 'reject' | 'regenerate' | 'convert'

const reasonDialogs = {
  'request-changes': {
    title: 'Request changes',
    description: 'Tell the candidate what to correct. They can edit and submit again with a new link.',
    confirmLabel: 'Request changes',
  },
  reject: {
    title: 'Reject candidate',
    description: 'The candidate is rejected. The reason is kept in the history.',
    confirmLabel: 'Reject',
  },
} as const

/** Only the actions that are legal for the candidate's current state are rendered. */
export function CandidateActions({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { run, pending, error, clearError } = useCandidateAction()
  const [dialog, setDialog] = useState<DialogName>()
  const [link, setLink] = useState<CandidateLink>()
  const id = candidate.id

  const actions = [
    canStartReview(candidate) && { label: 'Start review', onClick: () => void run(() => reviewCandidate(id, 'start-review')) },
    canDecide(candidate) && { label: 'Approve', onClick: () => void run(() => reviewCandidate(id, 'approve')) },
    canDecide(candidate) && { label: 'Request changes', onClick: () => open('request-changes') },
    canDecide(candidate) && { label: 'Reject', onClick: () => open('reject') },
    canRegenerate(candidate) && { label: 'Regenerate link', onClick: () => open('regenerate') },
    canConvert(candidate) && { label: 'Convert to employee', onClick: () => open('convert') },
  ].filter((action) => action !== false)

  function open(name: DialogName) {
    clearError()
    setDialog(name)
  }

  function close() {
    clearError()
    setDialog(undefined)
    setLink(undefined)
  }

  async function finish<T>(action: () => Promise<T>, alsoRefresh?: readonly QueryKey[]) {
    if ((await run(action, alsoRefresh)) !== undefined) close()
  }

  async function regenerate(sendEmail: boolean) {
    const issued = await run(() => regenerateLink(id, sendEmail))
    if (issued) setLink(issued)
  }

  return (
    <section aria-label="Actions" className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-2 empty:hidden">
        {actions.map((action) => (
          <Button
            key={action.label}
            variant={action.label === 'Approve' || action.label === 'Start review' ? 'default' : 'outline'}
            disabled={pending}
            onClick={action.onClick}
          >
            {action.label}
          </Button>
        ))}
      </div>
      {pending && !dialog && (
        <p role="status" className="text-sm text-slate-600">
          Working…
        </p>
      )}
      {error && !dialog && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      {(dialog === 'request-changes' || dialog === 'reject') && (
        <ReasonDialog
          {...reasonDialogs[dialog]}
          pending={pending}
          error={error}
          onClose={close}
          onConfirm={(reason) => void finish(() => decideCandidate(id, dialog, reason))}
        />
      )}
      {dialog === 'regenerate' && (
        <RegenerateLinkDialog link={link} pending={pending} error={error} onClose={close} onConfirm={(send) => void regenerate(send)} />
      )}
      {dialog === 'convert' && (
        <ConvertDialog
          candidateName={candidate.fullName}
          pending={pending}
          error={error}
          onClose={close}
          onConfirm={() => void finish(() => convertCandidate(id), [employeesQueryKey])}
        />
      )}
    </section>
  )
}
