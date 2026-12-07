import type { QueryKey } from '@tanstack/react-query'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { useCandidateAction } from '@/features/hr/shared/use-candidate-action'
import { ConfirmDialog } from '@/features/hr/shared/confirm-dialog'
import { ApproveDialog } from './approve-dialog'
import { canConvert, canDecide, canRegenerate } from './candidate-rules'
import {
  approveCandidate,
  convertCandidate,
  decideCandidate,
  regenerateLink,
  type ApproveBody,
  type ApproveResult,
  type CandidateDetail,
  type CandidateLink,
} from './candidates-api'
import { ReasonDialog } from './reason-dialog'
import { RegenerateLinkDialog } from './regenerate-link-dialog'

type DialogName = 'approve' | 'request-changes' | 'reject' | 'regenerate' | 'convert'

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
  const [approved, setApproved] = useState<ApproveResult>()
  const id = candidate.id

  const actions = [
    canDecide(candidate) && { label: 'Approve & Generate Contract', onClick: () => open('approve') },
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
    setApproved(undefined)
  }

  async function finish<T>(action: () => Promise<T>, alsoRefresh?: readonly QueryKey[]) {
    if ((await run(action, alsoRefresh)) !== undefined) close()
  }

  async function approve(body: ApproveBody) {
    const result = await run(() => approveCandidate(id, body))
    if (result) setApproved(result)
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
            variant={action.label === 'Approve & Generate Contract' ? 'default' : 'outline'}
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
      {dialog === 'approve' && (
        <ApproveDialog
          candidate={candidate}
          result={approved}
          pending={pending}
          error={error}
          onClose={close}
          onConfirm={(body) => void approve(body)}
        />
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
        <ConfirmDialog
          title="Convert to employee"
          description={`This creates an employee record for ${candidate.fullName}. It cannot be undone, and the candidate's documents can no longer be changed.`}
          confirmLabel="Convert to employee"
          pending={pending}
          error={error}
          onClose={close}
          onConfirm={() => void finish(() => convertCandidate(id), [employeesQueryKey])}
        />
      )}
    </section>
  )
}
