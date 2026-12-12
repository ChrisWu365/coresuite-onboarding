import { useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { CandidateApiError } from '@/api/candidate-api-error'
import { Button } from '@/components/ui/button'
import { OnboardingSummary } from '@/features/hr/shared/onboarding-summary'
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
    <>
      <section className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
        <h2 className="text-base font-semibold">Review your details</h2>
        <p className="text-sm text-slate-600">Check everything below, then submit. You can go back to change a step.</p>
        <OnboardingSummary source={form} />
      </section>
      <PortalDocuments token={token} documents={form.documents} onUploaded={onUploaded} onBlocked={onBlocked} />
      {problem && (
        <div role="alert" className="flex flex-col gap-2 rounded-lg border border-rose-200 bg-rose-50 p-4 text-sm text-rose-700">
          <p>{problem.message}</p>
          {problem.step && (
            <div>
              <Button type="button" variant="secondary" onClick={() => onGoTo(problem.step!)}>
                Go to {wizardSteps.find((step) => step.key === problem.step)!.label.toLowerCase()}
              </Button>
            </div>
          )}
        </div>
      )}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-between">
        <Button type="button" variant="secondary" disabled={pending} onClick={onBack}>
          Back
        </Button>
        <Button type="button" disabled={pending} onClick={() => void submit()}>
          {pending ? 'Submitting…' : 'Submit my details'}
        </Button>
      </div>
    </>
  )
}
