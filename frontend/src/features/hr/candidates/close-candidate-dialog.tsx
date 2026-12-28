import { closeCandidate, type CandidateDetail } from './candidates-api'
import { ReasonDialog } from './reason-dialog'

type Props = Readonly<{
  candidate: CandidateDetail
  onConflict: (message: string) => void
  /** The candidate signed while the dialog was open, so a reason no longer closes (AC-49.3). */
  onSigned?: () => void
  onClose: () => void
}>

/** AC-46.1 / AC-46.13: records why the candidate is closed. It cannot be undone and the candidate is not told. */
export function CloseCandidateDialog({ candidate: c, onConflict, onSigned, onClose }: Props) {
  return (
    <ReasonDialog
      title="Close candidate"
      description={`Closes the record of ${c.fullName}. This cannot be undone. Their link stops working, and they are not told by email.`}
      hint="Everyone who can open this candidate sees it. Do not write health, identity or bank details."
      confirmLabel="Close candidate"
      busyLabel="Closing…"
      cancelLabel="Keep open"
      tone="danger"
      send={async (reason) => {
        await closeCandidate(c.id, { reason })
        onClose()
      }}
      onConflict={onConflict}
      onOutcomeRequired={onSigned}
      onClose={onClose}
    >
      {c.status === 'ContractReady' && <p className="text-sm text-body">The agreement that was made but not signed is cancelled. The file is kept.</p>}
      <p className="text-[13px] text-muted-foreground">To start again with the same person, invite them as a new candidate.</p>
    </ReasonDialog>
  )
}
