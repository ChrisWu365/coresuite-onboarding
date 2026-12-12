import { Plus, Trash2, X } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { emptyQuestion, newOption, maxOptions, maxQuestions, minOptions, minQuestions, type QuizDraft } from './hs-quiz-rules'

type Props = Readonly<{ value: readonly QuizDraft[]; onChange: (next: QuizDraft[]) => void; disabled?: boolean }>

/** Edits 3-5 multiple-choice questions with 2-5 options each and one correct option (radio). */
export function HsQuizEditor({ value, onChange, disabled }: Props) {
  const update = (index: number, change: Partial<QuizDraft>) =>
    onChange(value.map((question, i) => (i === index ? { ...question, ...change } : question)))

  const removeOption = (index: number, optionIndex: number) => {
    const question = value[index]!
    const correct = question.correctOptionIndex
    // Keep the same option marked correct; removing the marked one moves the mark to the first.
    const next = optionIndex < correct ? correct - 1 : optionIndex === correct ? 0 : correct
    update(index, { options: question.options.filter((_, i) => i !== optionIndex), correctOptionIndex: next })
  }

  return (
    <div className="flex flex-col gap-3">
      {value.map((question, index) => {
        const n = index + 1
        return (
          <fieldset key={question.id} className="flex flex-col gap-2.5 rounded-card border border-border bg-subtle p-3.5" disabled={disabled}>
            <legend className="px-1.5 text-xs font-semibold text-body">Question {n}</legend>
            <div className="flex items-center gap-2">
              <Input
                aria-label={`Question ${n} text`}
                placeholder="Question"
                value={question.text}
                onChange={(event) => update(index, { text: event.target.value })}
              />
              <Button
                type="button"
                variant="ghost"
                size="sm"
                aria-label={`Remove question ${n}`}
                disabled={value.length <= minQuestions}
                onClick={() => onChange(value.filter((_, i) => i !== index))}
              >
                <Trash2 className="size-4" />
              </Button>
            </div>
            {question.options.map((option, optionIndex) => {
              const correct = question.correctOptionIndex === optionIndex
              return (
                <div key={option.id} className="flex items-center gap-2 pl-1">
                  <input
                    type="radio"
                    className="size-4 flex-none accent-success"
                    name={`quiz-${question.id}-correct`}
                    aria-label={`Question ${n} option ${optionIndex + 1} is correct`}
                    checked={correct}
                    onChange={() => update(index, { correctOptionIndex: optionIndex })}
                  />
                  <Input
                    aria-label={`Question ${n} option ${optionIndex + 1}`}
                    placeholder={`Option ${optionIndex + 1}`}
                    value={option.text}
                    onChange={(event) =>
                      update(index, { options: question.options.map((o, i) => (i === optionIndex ? { ...o, text: event.target.value } : o)) })
                    }
                  />
                  <span aria-hidden="true" className="w-[52px] flex-none text-xs font-medium text-success">
                    {correct ? 'Correct' : ''}
                  </span>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    aria-label={`Remove question ${n} option ${optionIndex + 1}`}
                    disabled={question.options.length <= minOptions}
                    onClick={() => removeOption(index, optionIndex)}
                  >
                    <X className="size-4" />
                  </Button>
                </div>
              )
            })}
            <div>
              <Button
                type="button"
                variant="ghost"
                size="sm"
                aria-label={`Add option to question ${n}`}
                disabled={question.options.length >= maxOptions}
                onClick={() => update(index, { options: [...question.options, newOption()] })}
              >
                <Plus className="size-4" />
                Add option
              </Button>
            </div>
          </fieldset>
        )
      })}
      <div className="flex items-center gap-3">
        <Button
          type="button"
          variant="secondary"
          size="sm"
          disabled={disabled || value.length >= maxQuestions}
          onClick={() => onChange([...value, emptyQuestion()])}
        >
          <Plus className="size-4" />
          Add question
        </Button>
        <span className="text-xs text-muted-foreground">
          {value.length} of {maxQuestions} questions
        </span>
      </div>
    </div>
  )
}
