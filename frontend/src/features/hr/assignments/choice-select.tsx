import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { selectClass } from './assignment-form-support'

export type ChoiceOption = { value: string; label: string }

/** What the calling page loaded for the select: options plus the query state, so the form never queries another feature. */
export type Choices = {
  options: ChoiceOption[]
  isPending: boolean
  isError: boolean
  onRetry: () => void
}

type Props = Readonly<{
  id: string
  label: string
  /** Prompt of the empty option, e.g. "Choose a site". */
  placeholder: string
  /** Plural noun for the messages, e.g. "sites". */
  noun: string
  emptyMessage: string
  choices: Choices
  /** Validation message for the field (client or server). */
  error: string | undefined
  selectProps: React.ComponentProps<'select'>
}>

/** True when the select cannot be used yet (loading, failed or nothing to choose). */
export function choicesUnavailable(choices: Choices) {
  return choices.isPending || choices.isError || choices.options.length === 0
}

export function ChoiceSelect({ id, label, placeholder, noun, emptyMessage, choices, error, selectProps }: Props) {
  const failed = choices.isError && !choices.isPending
  const empty = !choices.isPending && !failed && choices.options.length === 0
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <select id={id} className={selectClass} aria-invalid={!!error} disabled={choicesUnavailable(choices)} {...selectProps}>
        <option value="">{choices.isPending ? 'Loading…' : placeholder}</option>
        {choices.options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </select>
      {failed && (
        <div role="alert" className="flex items-center gap-2 text-sm text-rose-700">
          Could not load the {noun}.
          <Button type="button" variant="outline" size="sm" onClick={choices.onRetry}>
            Retry
          </Button>
        </div>
      )}
      {error && (
        <p id={`${id}-error`} role="alert" className="text-xs text-rose-700">
          {error}
        </p>
      )}
      {empty && <p className="text-sm text-slate-600">{emptyMessage}</p>}
    </div>
  )
}
