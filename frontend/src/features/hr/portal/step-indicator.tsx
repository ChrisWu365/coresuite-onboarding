import { wizardSteps, type WizardStep } from './wizard-steps'

/** "Step 2 of 5" and one bar segment per step: it fits a 360 px screen, unlike a row of step names. */
export function StepIndicator({ current, completed }: Readonly<{ current: WizardStep; completed: readonly string[] }>) {
  const index = wizardSteps.findIndex((step) => step.key === current)
  return (
    <nav aria-label="Progress" className="flex flex-col gap-2">
      <p className="text-sm font-medium">
        Step {index + 1} of {wizardSteps.length}: {wizardSteps[index]!.label}
      </p>
      <ol className="flex gap-1">
        {wizardSteps.map((step, position) => (
          <li
            key={step.key}
            aria-current={step.key === current ? 'step' : undefined}
            className={`h-1.5 flex-1 rounded-full ${
              step.key === current ? 'bg-indigo-600' : completed.includes(step.key) ? 'bg-emerald-500' : 'bg-slate-200'
            }`}
          >
            <span className="sr-only">
              {position + 1}. {step.label}
              {completed.includes(step.key) ? ' (complete)' : ''}
            </span>
          </li>
        ))}
      </ol>
    </nav>
  )
}
