import type { QueryKey } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { useCandidateAction } from '@/features/hr/shared/use-candidate-action'
import { ConfirmDialog } from '@/features/hr/shared/confirm-dialog'
import { ApproveDialog } from './approve-dialog'
import { canActivate, canDecide, canRegenerate } from './candidate-rules'
import {
  activateCandidate,
  approveCandidate,
  decideCandidate,
  regenerateLink,
  type ApproveBody,
  type ApproveResult,
  type CandidateDetail,
  type CandidateLink,
} from './candidates-api'
import { ReasonDialog } from './reason-dialog'
import { RegenerateLinkDialog } from './regenerate-link-dialog'

type DialogName = 'approve' | 'request-changes' | 'reject' | 'regenerate' | 'activate'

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

/** Only the actions that are legal for the candidate's current state are rendered, as the buttons of the page header. */
export function CandidateActions({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { run, pending, error, clearError } = useCandidateAction()
  const [dialog, setDialog] = useState<DialogName>()
  const [link, setLink] = useState<CandidateLink>()
  const [approved, setApproved] = useState<ApproveResult>()
  const navigate = useNavigate()
  const id = candidate.id
  const canManage = useCan('candidates.manage')
  const { all: seesAllDetails, personal } = useDetailAccess()
  // Approving means checking every detail and confirming the pay rate, so it needs the permissions for all three (AC-31.15).
  const canApprove = canManage && seesAllDetails
  // AC-31.26: the server refuses an expired visa, which would state a withheld value, so activating needs personal details only.
  const canActivateWorker = canManage && personal

  // AC-22.16: the destructive action first, the page's one primary action last.
  const actions = [
    canManage && canDecide(candidate) && { label: 'Reject', variant: 'danger' as const, onClick: () => open('reject') },
    canManage && canDecide(candidate) && { label: 'Request changes', variant: 'secondary' as const, onClick: () => open('request-changes') },
    canApprove && canDecide(candidate) && { label: 'Approve & Generate Contract', variant: 'primary' as const, onClick: () => open('approve') },
    canManage && canRegenerate(candidate) && { label: 'Regenerate link', variant: 'secondary' as const, onClick: () => open('regenerate') },
    canActivateWorker && canActivate(candidate) && { label: 'Activate worker', variant: 'primary' as const, onClick: () => open('activate') },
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

  async function activate() {
    const employee = await run(() => activateCandidate(id), [employeesQueryKey])
    if (!employee) return
    close()
    await navigate({ to: '/app/employees/$employeeId', params: { employeeId: employee.id } })
  }

  async function regenerate(sendEmail: boolean) {
    const issued = await run(() => regenerateLink(id, sendEmail))
    if (issued) setLink(issued)
  }

  return (
    <section aria-label="Actions" className="flex flex-wrap items-center justify-end gap-2">
      {actions.map((action) => (
        <Button key={action.label} variant={action.variant} disabled={pending} onClick={action.onClick}>
          {action.label}
        </Button>
      ))}
      {pending && !dialog && (
        <p role="status" className="w-full text-right text-sm text-muted-foreground">
          Working…
        </p>
      )}
      {error && !dialog && (
        <p role="alert" className="w-full text-right text-sm text-danger">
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
      {dialog === 'activate' && (
        <ConfirmDialog
          title="Activate worker"
          description={`This creates ${candidate.fullName} as an active employee and moves their documents, signed agreement and H&S results to the employee. It cannot be undone, and the candidate's documents can no longer be changed.`}
          confirmLabel="Activate worker"
          pending={pending}
          error={error}
          onClose={close}
          onConfirm={() => void activate()}
        />
      )}
    </section>
  )
}
