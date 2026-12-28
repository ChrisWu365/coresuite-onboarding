import { useNavigate } from '@tanstack/react-router'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { useCandidateAction } from '@/features/hr/shared/use-candidate-action'
import { ConfirmDialog } from '@/features/hr/shared/confirm-dialog'
import { useBypassUnsaved } from '@/components/unsaved/use-unsaved'
import { ApproveDialog } from './approve-dialog'
import { CloseCandidateDialog } from './close-candidate-dialog'
import { CloseSignedDialog } from './close-signed-dialog'
import { CorrectDetailsSheet } from './correct-details-sheet'
import { RequestChangesDialog } from './request-changes-dialog'
import { canActivate, canClose, canCorrect, canDecide, canRegenerate, closesWithOutcome } from './candidate-rules'
import {
  activateCandidate,
  approveCandidate,
  regenerateLink,
  type ApproveBody,
  type ApproveResult,
  type CandidateDetail,
  type CandidateLink,
} from './candidates-api'
import { RegenerateLinkDialog } from './regenerate-link-dialog'

type DialogName = 'approve' | 'request-changes' | 'close' | 'close-signed' | 'correct' | 'regenerate' | 'activate'

/** Only the actions that are legal for the candidate's current state are rendered, as the buttons of the page header. */
export function CandidateActions({ candidate }: Readonly<{ candidate: CandidateDetail }>) {
  const { run, pending, error, clearError } = useCandidateAction()
  const [dialog, setDialog] = useState<DialogName>()
  const [link, setLink] = useState<CandidateLink>()
  const [approved, setApproved] = useState<ApproveResult>()
  // The record changed while a form was open (409): the dialog is gone and the page shows the current state.
  const [conflict, setConflict] = useState<string>()
  // AC-49.3: the reason was sent for a candidate who had signed meanwhile.
  const [signedMeanwhile, setSignedMeanwhile] = useState(false)
  const navigate = useNavigate()
  const bypass = useBypassUnsaved()
  const id = candidate.id
  const canManage = useCan('candidates.manage')
  const canOpenEmployee = useCan('employees.read')
  const { all: seesAllDetails, personal } = useDetailAccess()
  // Approving means checking every detail and confirming the pay rate, so it needs the permissions for all three (AC-31.15).
  const canApprove = canManage && seesAllDetails
  // AC-31.26: the server refuses an expired visa, which would state a withheld value, so activating needs personal details only.
  const canActivateWorker = canManage && personal

  // AC-22.16: the destructive action first, the page's one primary action last.
  const actions = [
    canManage && canClose(candidate) && { label: 'Close candidate', variant: 'danger' as const, onClick: () => open(closesWithOutcome(candidate) ? 'close-signed' : 'close') },
    canManage && canCorrect(candidate) && { label: 'Correct details', variant: 'secondary' as const, onClick: () => open('correct') },
    canManage && canRegenerate(candidate) && { label: 'Regenerate link', variant: 'secondary' as const, onClick: () => open('regenerate') },
    canManage && canDecide(candidate) && { label: 'Request changes', variant: 'secondary' as const, onClick: () => open('request-changes') },
    canApprove && canDecide(candidate) && { label: 'Approve & Generate Contract', variant: 'primary' as const, onClick: () => open('approve') },
    canActivateWorker && canActivate(candidate) && { label: 'Activate worker', variant: 'primary' as const, onClick: () => open('activate') },
  ].filter((action) => action !== false)

  function open(name: DialogName) {
    clearError()
    setConflict(undefined)
    setSignedMeanwhile(false)
    setDialog(name)
  }

  function close() {
    clearError()
    setDialog(undefined)
    setLink(undefined)
    setApproved(undefined)
  }

  function refused(message: string) {
    close()
    setConflict(message)
  }

  function refusedAsSigned() {
    close()
    setSignedMeanwhile(true)
  }

  async function approve(body: ApproveBody) {
    const result = await run(() => approveCandidate(id, body))
    if (result) setApproved(result)
  }

  async function activate() {
    const employee = await run(() => activateCandidate(id), [employeesQueryKey])
    if (!employee) return
    close()
    // AC-48.9: without `employees.read` the message shows here, on this page's own history entry.
    if (!canOpenEmployee) {
      await navigate({ to: '.', replace: true, state: (state) => ({ ...state, activated: true }), resetScroll: false })
      return
    }
    // The app's own move after activation: a file still chosen on this page is not asked about (AC-48.20).
    await bypass(() => navigate({ to: '/app/employees/$employeeId', params: { employeeId: employee.id }, state: { activated: true } }))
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
      {(error || conflict) && !dialog && (
        <p role="alert" className="w-full text-right text-sm text-danger">
          {error ?? conflict}
        </p>
      )}
      {signedMeanwhile && (
        <Alert tone="danger" title="The candidate has signed the agreement" className="w-full text-left">
          Nothing was closed. Choose “Close candidate” again and say what happened.
        </Alert>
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
      {dialog === 'request-changes' && <RequestChangesDialog candidate={candidate} onConflict={refused} onClose={close} />}
      {dialog === 'close' && <CloseCandidateDialog candidate={candidate} onConflict={refused} onSigned={refusedAsSigned} onClose={close} />}
      {dialog === 'close-signed' && <CloseSignedDialog candidate={candidate} onConflict={refused} onClose={close} />}
      {dialog === 'correct' && <CorrectDetailsSheet candidate={candidate} onConflict={refused} onClose={close} />}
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
