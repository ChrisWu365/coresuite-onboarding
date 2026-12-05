import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ActivationBlockedError } from '@/api/employee-api-error'
import { errorMessage } from '@/api/api-field-error'
import { employeeDetailKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { ActivationOverrideDialog } from './activation-override-dialog'
import { activateEmployee, type EmployeeDetail } from './employees-api'

/**
 * The "Activate" action of an onboarding employee. A plain activation that the readiness guards block opens the
 * override dialog; any other failure is shown inline. Nothing is rendered for other statuses.
 */
export function ActivateEmployee({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const queryClient = useQueryClient()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()
  const [missingItems, setMissingItems] = useState<string[]>()
  if (employee.lifecycleStatus !== 'OnboardingInProgress') return null

  const refresh = () => queryClient.invalidateQueries({ queryKey: employeeDetailKey(employee.id) })

  async function activate() {
    setPending(true)
    setError(undefined)
    try {
      await activateEmployee(employee.id)
      await refresh()
    } catch (failure) {
      if (failure instanceof ActivationBlockedError) setMissingItems(failure.missingItems)
      else {
        setError(errorMessage(failure))
        // The status may have changed meanwhile: the page shows the truth.
        void refresh()
      }
    } finally {
      setPending(false)
    }
  }

  return (
    <>
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      <Button size="sm" disabled={pending} onClick={() => void activate()}>
        {pending ? 'Activating…' : 'Activate'}
      </Button>
      {missingItems && (
        <ActivationOverrideDialog
          employeeId={employee.id}
          missingItems={missingItems}
          onDone={() => {
            setMissingItems(undefined)
            void refresh()
          }}
          onClose={() => setMissingItems(undefined)}
        />
      )}
    </>
  )
}
