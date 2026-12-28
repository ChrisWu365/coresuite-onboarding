import { ActionDialog } from '@/components/ui/action-dialog'
import { cancelOffboarding, type EmployeeDetail } from './employees-api'

type Props = Readonly<{
  employee: EmployeeDetail
  onDone: () => void
  /** A 409: the status changed meanwhile, so the parent shows the message and refreshes. */
  onConflict: (message: string) => void
  onClose: () => void
}>

export function CancelOffboardingDialog({ employee, onDone, onConflict, onClose }: Props) {
  return (
    <ActionDialog
      title="Cancel offboarding"
      description={
        <>
          <span className="block">{`${employee.fullName} goes back to the status they had before. The planned last day and the notes are removed; the history keeps the date.`}</span>
          <span className="mt-2 block">{`H&S documents assigned to others during the offboarding were not assigned to ${employee.fullName}. Check them afterwards.`}</span>
        </>
      }
      confirmLabel="Cancel offboarding"
      cancelLabel="Keep offboarding"
      busyLabel="Cancelling…"
      action={() => cancelOffboarding(employee.id)}
      onDone={onDone}
      onConflict={onConflict}
      onClose={onClose}
    />
  )
}
