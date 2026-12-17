import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { employeesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { CompleteOffboardingDialog } from './complete-offboarding-dialog'
import type { EmployeeDetail } from './employees-api'
import { StartOffboardingDialog } from './start-offboarding-dialog'

/**
 * "Start offboarding" for onboarding / active employees, "Complete offboarding" while offboarding is in progress;
 * no button for an inactive employee. A refused transition (409) closes the dialog and is shown beside the actions,
 * which stay mounted even when the refreshed status no longer offers an action.
 */
export function OffboardingActions({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const queryClient = useQueryClient()
  const [dialog, setDialog] = useState<'start' | 'complete'>()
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
  const open = () => {
    setConflict(undefined)
    setDialog(canStart ? 'start' : 'complete')
  }

  return (
    <>
      {conflict && (
        <p role="alert" className="text-sm text-danger">
          {conflict}
        </p>
      )}
      {actionable && canManage && (
        <Button variant="secondary" size="sm" onClick={open}>
          {canStart ? 'Start offboarding' : 'Complete offboarding'}
        </Button>
      )}
      {actionable && dialog === 'start' && (
        <StartOffboardingDialog employeeId={employee.id} onDone={done} onConflict={refused} onClose={close} />
      )}
      {actionable && dialog === 'complete' && (
        <CompleteOffboardingDialog employeeId={employee.id} onDone={done} onConflict={refused} onClose={close} />
      )}
    </>
  )
}
