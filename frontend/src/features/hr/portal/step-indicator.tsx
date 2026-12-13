import { cn } from 'cn'
import { wizardSteps, type WizardStep } from './wizard-steps'

/** "Step 2 of 5" and one bar segment per step: it fits a 360 px screen, unlike a row of step names. */
export function StepIndicator({ current, completed }: Readonly<{ current: WizardStep; completed: readonly string[] }>) {
  const index = wizardSteps.findIndex((step) => step.key === current)
  return (
    <nav aria-label="Progress" className="flex flex-col gap-2">
      <p className="text-[13px] font-semibold text-foreground">
        Step {index + 1} of {wizardSteps.length}: {wizardSteps[index]!.label}
      </p>
      <ol className="flex gap-1">
        {wizardSteps.map((step, position) => (
          <li
            key={step.key}
            aria-current={step.key === current ? 'step' : undefined}
            className={cn('h-1.5 flex-1 rounded-full', step.key === current ? 'bg-accent' : completed.includes(step.key) ? 'bg-success' : 'bg-border')}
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
