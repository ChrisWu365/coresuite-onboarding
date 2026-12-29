import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { deletionReasons } from './deletion-text'
import type { TenantDetail } from './platform-api'

type Props = Readonly<{ deletion: NonNullable<TenantDetail['deletion']>; onCancel: () => void }>

/** AC-60.4, AC-60.22: the day of the deletion, or that it is on hold, and the way back. */
export function LeavingNotice({ deletion, onCancel }: Props) {
  const action = (
    <Button variant="secondary" onClick={onCancel}>
      Cancel the deletion
    </Button>
  )
  if (deletion.onHold) {
    return (
      <Alert tone="danger" title="The deletion of this company is on hold" action={action}>
        A backup from the waiting period was restored. The request may have been cancelled after that backup, so the company stays closed and is not deleted. Cancel
        the request; if the company really leaves, ask for its deletion again.
      </Alert>
    )
  }
  const reason = deletionReasons[deletion.reason]
  return (
    <Alert tone="warning" title={`This company is deleted on ${formatNzDate(deletion.dueAt)}`} action={action}>
      Reason: {reason.charAt(0).toLowerCase() + reason.slice(1)}. Asked for on {formatNzDate(deletion.requestedAt)}. Until then its owners can export the data; nobody
      can change anything.
    </Alert>
  )
}
