import { Link, useRouterState } from '@tanstack/react-router'
import { useEffect, useState } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { useReportUnsaved, useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { some } from './bulk-counts'
import { BulkFrame } from './bulk-frame'
import { canCheckAgain } from './activation-texts'
import { ActivationContent } from './activation-views'
import { useActivationRun } from './use-activation-run'

type Props = Readonly<{
  /** The selection as it was when the dialog opened: nobody else is reached. */
  ids: string[]
  /** These leave the selection, when the dialog goes away. */
  onLeave: (ids: readonly string[]) => void
  onReturnFocus: () => void
  onClose: () => void
}>

export function ActivateDialog({ ids, onLeave, onReturnFocus, onClose }: Props) {
  const flow = useActivationRun(ids, onLeave)
  const running = flow.step.name === 'running'
  const form = useUnsavedForm()
  // While it runs, leaving is asked about: the rest would not follow.
  useReportUnsaved(form, running, running ? 'activating' : 'discard')
  // Every change of the address closes it (Back, Forward, also of the tab alone, where the list stays).
  const address = useRouterState({ select: (state) => state.location.href })
  const [openedAt] = useState(address)
  useEffect(() => {
    if (address !== openedAt) onClose()
  }, [address, openedAt, onClose])

  return (
    <BulkFrame
      title="Activate candidates"
      step={flow.step.name}
      locked={running}
      holdFocus
      onClose={onClose}
      onReturnFocus={onReturnFocus}
      footer={<Footer flow={flow} onClose={onClose} />}
    >
      <ActivationContent step={flow.step} />
    </BulkFrame>
  )
}

const EmployeesLink = () => (
  <Button asChild variant="secondary">
    <Link to="/app/employees">Go to employees</Link>
  </Button>
)

type FooterProps = Readonly<{ flow: ReturnType<typeof useActivationRun>; onClose: () => void }>

function Footer({ flow, onClose }: FooterProps) {
  const { step } = flow
  const mayOpenEmployees = useCan('employees.read')
  if (step.name === 'running') {
    return (
      // Not `disabled`: that would drop the focus. Stopping a second time changes nothing.
      <Button variant="secondary" className="aria-disabled:cursor-default aria-disabled:opacity-50" aria-disabled={step.stopping} onClick={flow.stop}>
        {step.stopping ? 'Stopping…' : 'Stop'}
      </Button>
    )
  }
  if (step.name === 'result') {
    // Also when others activated them: they are employees now.
    const employed = step.report.people.some((person) => person.outcome === 'Done' || person.outcome === 'AlreadyActivated')
    return (
      <>
        {canCheckAgain(step.report.people) && (
          <Button variant="secondary" onClick={flow.check}>
            Check again
          </Button>
        )}
        {employed && mayOpenEmployees && <EmployeesLink />}
        <Button onClick={onClose}>Done</Button>
      </>
    )
  }
  const will = step.name === 'review' ? Number(step.result.doneCount) : 0
  const named = step.name === 'review' && step.result.people.some((person) => person.outcome === 'AlreadyActivated')
  return (
    <>
      <Button variant="secondary" onClick={onClose}>
        {step.name === 'lost' || flow.ran ? 'Close' : 'Cancel'}
      </Button>
      {named && mayOpenEmployees && <EmployeesLink />}
      {step.name === 'review' && will > 0 && <Button onClick={() => flow.activate(step.result)}>{`Activate ${some(will)}`}</Button>}
      {step.name === 'lost' && <Button onClick={flow.check}>Check again</Button>}
      {step.name === 'failed' && <Button onClick={flow.check}>Try again</Button>}
    </>
  )
}
