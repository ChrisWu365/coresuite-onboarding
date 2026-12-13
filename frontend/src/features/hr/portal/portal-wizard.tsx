import { useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { HealthStep } from './health-step'
import { IdentityStep } from './identity-step'
import { PortalIntro } from './portal-intro'
import { portalQueryKey, type PortalBlock, type PortalForm, type PortalStep, type PortalSubmitted } from './portal-api'
import { ReviewStep } from './review-step'
import { RightToWorkStep } from './right-to-work-step'
import { StepIndicator } from './step-indicator'
import { TaxAndBankStep } from './tax-and-bank-step'
import { firstIncompleteStep, wizardSteps, type WizardStep } from './wizard-steps'

type Props = Readonly<{
  token: string
  form: PortalForm
  onSubmitted: (result: PortalSubmitted) => void
  onBlocked: (block: PortalBlock) => void
}>

/**
 * One step at a time. A step is saved by its own Next and the server's `completedSteps` go into the cache. The saved
 * answers are re-read only where they are shown again (the review, and Back after a save), so a walk through the wizard stays
 * within the public rate limit (30 requests a minute per address).
 */
export function PortalWizard({ token, form: observed, onSubmitted, onBlocked }: Props) {
  const queryClient = useQueryClient()
  const key = portalQueryKey(token)
  // The cache is updated before the query's observers are notified: reading it keeps a step that opens right after a
  // refresh from starting with the answers from before it.
  const form = queryClient.getQueryData<PortalForm>(key) ?? observed
  const [step, setStep] = useState<WizardStep>(() => firstIncompleteStep(form.completedSteps))
  const position = wizardSteps.findIndex((candidate) => candidate.key === step)
  // True from a saved step until the answers are read again: Back re-reads only when something was saved meanwhile.
  const unread = useRef(false)
  const refresh = async () => {
    unread.current = false
    await queryClient.invalidateQueries({ queryKey: key })
  }
  const open = async (target: WizardStep) => {
    if (unread.current) await refresh()
    setStep(target)
  }
  const onSaved = async (completedSteps: PortalStep[]) => {
    queryClient.setQueryData<PortalForm>(key, (old) => old && { ...old, completedSteps })
    unread.current = true
    const target = wizardSteps[position + 1]!.key
    // The review shows the server's view of everything saved.
    if (target === 'Review') await open(target)
    else setStep(target)
  }
  const previous = position > 0 ? wizardSteps[position - 1]!.key : undefined
  const back = previous ? () => void open(previous) : undefined
  const common = { token, form, onSaved, onBack: back, onBlocked }

  return (
    <>
      <PortalIntro form={observed}>
        <StepIndicator current={step} completed={form.completedSteps} />
      </PortalIntro>
      {step === 'Identity' && <IdentityStep {...common} />}
      {step === 'RightToWork' && <RightToWorkStep {...common} />}
      {step === 'TaxAndBank' && <TaxAndBankStep {...common} />}
      {step === 'Health' && <HealthStep {...common} />}
      {step === 'Review' && (
        <ReviewStep
          token={token}
          form={form}
          onBack={back!}
          onGoTo={(target) => void open(target)}
          onUploaded={() => void refresh()}
          onSubmitted={onSubmitted}
          onBlocked={onBlocked}
        />
      )}
      <p className="text-center text-xs text-muted-foreground">Your progress is saved at every step.</p>
    </>
  )
}
