import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { CancelOffboardingDialog } from './cancel-offboarding-dialog'
import { ChangeLastDayDialog } from './change-last-day-dialog'
import { CompleteOffboardingDialog } from './complete-offboarding-dialog'
import type { EmployeeDetail } from './employees-api'
import { StartOffboardingDialog } from './start-offboarding-dialog'

/**
 * "Start offboarding" for onboarding / active employees; while offboarding is in progress, cancel it, change its last day or complete it;
 * no button for an inactive employee. A refused transition (409) closes the dialog and is shown beside the actions,
 * which stay mounted even when the refreshed status no longer offers an action.
 */
export function OffboardingActions({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const queryClient = useQueryClient()
  const [dialog, setDialog] = useState<'start' | 'complete' | 'cancel' | 'last-day'>()
  const [conflict, setConflict] = useState<string>()
  const canManage = useCan('employees.manage')
  const status = employee.lifecycleStatus
  const canStart = status === 'OnboardingInProgress' || status === 'Active'
  const actionable = canStart || status === 'OffboardingInProgress'

  const close = () => setDialog(undefined)
  // Detail and list both change (status, ended assignments), so the whole employees tree is refreshed.
  const refresh = () => void queryClient.invalidateQueries({ queryKey: employeesQueryKey })
  const done = () => {
    close()
    refresh()
  }
  // The status changed meanwhile: show the reason and let the page show the truth.
  const refused = (message: string) => {
    close()
    setConflict(message)
    refresh()
  }
  const open = (name: NonNullable<typeof dialog>) => {
    setConflict(undefined)
    setDialog(name)
  }
  const offboarding = status === 'OffboardingInProgress'

  return (
    <>
      {conflict && (
        <p role="alert" className="text-sm text-danger">
          {conflict}
        </p>
      )}
      {offboarding && canManage && (
        <>
          <Button variant="secondary" size="sm" onClick={() => open('cancel')}>
            Cancel offboarding
          </Button>
          <Button variant="secondary" size="sm" onClick={() => open('last-day')}>
            Change last day
          </Button>
        </>
      )}
      {actionable && canManage && (
        <Button variant="secondary" size="sm" onClick={() => open(canStart ? 'start' : 'complete')}>
          {canStart ? 'Start offboarding' : 'Complete offboarding'}
        </Button>
      )}
      {offboarding && dialog === 'cancel' && <CancelOffboardingDialog employee={employee} onDone={done} onConflict={refused} onClose={close} />}
      {offboarding && dialog === 'last-day' && <ChangeLastDayDialog employee={employee} onDone={done} onConflict={refused} onClose={close} />}
      {actionable && dialog === 'start' && (
        <StartOffboardingDialog employeeId={employee.id} onDone={done} onConflict={refused} onClose={close} />
      )}
      {actionable && dialog === 'complete' && (
        <CompleteOffboardingDialog employeeId={employee.id} onDone={done} onConflict={refused} onClose={close} />
      )}
    </>
  )
}
