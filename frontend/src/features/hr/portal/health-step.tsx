import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { Label } from '@/components/ui/label'
import { healthQuestions, type HealthQuestionKey } from '@/features/hr/shared/onboarding-labels'
import { needsFollowUp } from './health'
import { saveHealth, type HealthBody } from './portal-api'
import { healthFields, healthSchema, type HealthValues } from './step-schemas'
import { runSave, StepShell, type StepProps } from './step-shell'

type Answer = HealthValues[HealthQuestionKey]

const textareaClass =
  'w-full rounded-lg border border-input bg-transparent px-2.5 py-1.5 text-base aria-invalid:border-destructive md:text-sm'

/** Step 4 (AC-10.15): five yes / no declarations; details are asked when the answer needs a follow-up. */
export function HealthStep({ token, form: saved, onSaved, onBack, onBlocked }: StepProps) {
  const defaults = Object.fromEntries(
    healthQuestions.map(({ key }) => {
      const answer = saved.onboarding.health?.[key]
      const value: Answer = { answer: answer ? (answer.yes ? 'yes' : 'no') : '', details: answer?.details ?? '' }
      return [key, value]
    }),
  ) as HealthValues
  const form = useForm<HealthValues>({ resolver: zodResolver(healthSchema), defaultValues: defaults })
  const { errors, isSubmitting } = form.formState
  const watched = useWatch({ control: form.control })

  const onSubmit = form.handleSubmit((entered) =>
    runSave(form, [...healthFields], onBlocked, async () => {
      const body = Object.fromEntries(
        healthQuestions.map(({ key }) => [key, { yes: entered[key].answer === 'yes', details: entered[key].details.trim() || null }]),
      ) as HealthBody
      const saved = await saveHealth(token, body)
      await onSaved(saved.completedSteps)
    }),
  )

  return (
    <StepShell title="Health declarations" onSubmit={() => void onSubmit()} onBack={onBack} pending={isSubmitting} rootError={errors.root?.message}>
      <p className="text-sm text-slate-600">
        These help us keep food production safe. Your answers are only seen by HR.
      </p>
      {healthQuestions.map(({ key, label }) => {
        const answer = watched[key]?.answer ?? ''
        const detailsError = errors[key]?.details?.message
        return (
          <fieldset key={key} className="flex flex-col gap-2 border-t border-slate-100 pt-3">
            <legend className="text-sm font-medium">{label}</legend>
            <div className="flex gap-6">
              {(['yes', 'no'] as const).map((choice) => (
                <label key={choice} className="flex min-h-8 items-center gap-2 text-sm">
                  <input type="radio" value={choice} className="size-4 accent-slate-900" {...form.register(`${key}.answer`)} />
                  {choice === 'yes' ? 'Yes' : 'No'}
                </label>
              ))}
            </div>
            {errors[key]?.answer && (
              <p role="alert" className="text-xs text-rose-700">
                {errors[key].answer.message}
              </p>
            )}
            {answer !== '' && (
              <div className="flex flex-col gap-1.5">
                <Label htmlFor={`portal-${key}-details`}>
                  {needsFollowUp(key, answer === 'yes') ? 'Please give details' : 'Details (optional)'}
                </Label>
                <textarea
                  id={`portal-${key}-details`}
                  rows={2}
                  maxLength={500}
                  className={textareaClass}
                  aria-invalid={!!detailsError}
                  aria-describedby={detailsError ? `portal-${key}-details-error` : undefined}
                  {...form.register(`${key}.details`)}
                />
                {detailsError && (
                  <p id={`portal-${key}-details-error`} role="alert" className="text-xs text-rose-700">
                    {detailsError}
                  </p>
                )}
              </div>
            )}
          </fieldset>
        )
      })}
    </StepShell>
  )
}
