import { useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { CandidateApiError } from '@/api/candidate-api-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { OnboardingSummary } from '@/features/hr/shared/onboarding-summary'
import { PortalCard } from '@/features/hr/shared/portal-states'
import { PortalApiError, submitPortalForm, type PortalBlock, type PortalForm, type PortalSubmitted } from './portal-api'
import { PortalDocuments } from './portal-documents'
import { stepOfField, wizardSteps, type WizardStep } from './wizard-steps'

type Props = Readonly<{
  token: string
  form: PortalForm
  onBack: () => void
  onGoTo: (step: WizardStep) => void
  onUploaded: () => void
  onSubmitted: (result: PortalSubmitted) => void
  onBlocked: (block: PortalBlock) => void
}>

/** Step 5 (AC-10.7): everything saved so far, optional extra documents, and the submit. */
export function ReviewStep({ token, form, onBack, onGoTo, onUploaded, onSubmitted, onBlocked }: Props) {
  const [pending, setPending] = useState(false)
  const [problem, setProblem] = useState<{ message: string; step: WizardStep | undefined }>()

  async function submit() {
    setPending(true)
    setProblem(undefined)
    try {
      onSubmitted(await submitPortalForm(token))
    } catch (error) {
      if (error instanceof PortalApiError && error.block) {
        onBlocked(error.block)
        return
      }
      // The 400 names the first missing field: say what is missing and offer the step that owns it.
      const field = error instanceof CandidateApiError ? Object.keys(error.fieldErrors)[0] : undefined
      setProblem({ message: errorMessage(error), step: stepOfField(field) })
    } finally {
      setPending(false)
    }
  }

  return (
    <PortalCard title="Review your details" level={2}>
      <p className="text-sm text-body">Check everything below, then submit. You can go back to change a step.</p>
      <OnboardingSummary source={form} compact />
      <PortalDocuments token={token} documents={form.documents} onUploaded={onUploaded} onBlocked={onBlocked} />
      {problem && (
        <Alert
          tone="danger"
          title={problem.message}
          action={
            problem.step && (
              <Button type="button" variant="secondary" onClick={() => onGoTo(problem.step!)}>
                Go to {wizardSteps.find((step) => step.key === problem.step)!.label.toLowerCase()}
              </Button>
            )
          }
        />
      )}
      <div className="flex flex-col gap-2.5 pt-1">
        <Button type="button" size="lg" className="w-full" disabled={pending} onClick={() => void submit()}>
          {pending ? 'Submitting…' : 'Submit my details'}
        </Button>
        <Button type="button" size="lg" variant="secondary" className="w-full" disabled={pending} onClick={onBack}>
          Back
        </Button>
      </div>
    </PortalCard>
  )
}
