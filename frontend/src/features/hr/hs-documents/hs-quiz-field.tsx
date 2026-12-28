import { useState } from 'react'
import type { FieldPath, FieldValues, UseFormReturn } from 'react-hook-form'
import { ApiFieldError } from '@/api/api-field-error'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { HsQuizEditor } from './hs-quiz-editor'
import { draftFrom, toPayload, validateQuiz, type QuizDraft, type QuizQuestion } from './hs-quiz-rules'

/** The quiz part of the upload / publish sheet: the draft, the optional switch and the error. */
export function useQuizDraft(initial?: readonly QuizQuestion[] | null) {
  const [enabled, setEnabled] = useState(!!initial?.length)
  const [questions, setQuestions] = useState<QuizDraft[]>(() => draftFrom(initial))
  const [error, setError] = useState<string>()
  // What the sheet opened with: the draft is compared by content, not by its generated ids (AC-48.15).
  const [opened] = useState(() => ({ enabled, content: contentOf(questions) }))
  const changed = enabled !== opened.enabled || contentOf(questions) !== opened.content

  /** The quiz to send (`null` = none), or undefined with the error set when it is invalid. */
  const resolve = (required: boolean): QuizQuestion[] | null | undefined => {
    if (!required && !enabled) return null
    const problem = validateQuiz(questions)
    setError(problem)
    return problem ? undefined : toPayload(questions)
  }
  const change = (next: QuizDraft[]) => {
    setQuestions(next)
    setError(undefined)
  }
  return { changed, enabled, setEnabled, questions, change, error, setError, resolve }
}

const contentOf = (quiz: readonly QuizDraft[]) =>
  JSON.stringify(quiz.map((q) => [q.text, q.options.map((option) => option.text), q.correctOptionIndex]))

type Props = Readonly<{ required: boolean; draft: ReturnType<typeof useQuizDraft>; disabled?: boolean }>

/** Mandatory documents always need a quiz; for the others an "Add quiz" switch turns it on. */
export function HsQuizField({ required, draft, disabled }: Props) {
  return (
    <section aria-label="Quiz" className="flex flex-col gap-3">
      <div className="flex items-center justify-between gap-2 border-b border-border pb-2.5">
        <h3 className="text-[13px] font-semibold text-foreground">Quiz</h3>
        {required ? (
          <span className="text-xs text-muted-foreground">Required</span>
        ) : (
          <div className="flex items-center gap-2">
            <Switch id="hs-add-quiz" checked={draft.enabled} disabled={disabled} onCheckedChange={draft.setEnabled} />
            <Label htmlFor="hs-add-quiz">Add quiz</Label>
          </div>
        )}
      </div>
      {required && (
        <p className="text-xs text-muted-foreground">
          A mandatory document needs a quiz of 3 to 5 questions. Select the correct answer of each.
        </p>
      )}
      {!required && !draft.enabled && (
        <p className="text-xs text-muted-foreground">Optional for a document that is not mandatory. Employees then only read and acknowledge it.</p>
      )}
      {(required || draft.enabled) && <HsQuizEditor value={draft.questions} onChange={draft.change} disabled={disabled} />}
      {draft.error && (
        <p role="alert" className="text-xs font-medium text-danger">
          {draft.error}
        </p>
      )}
    </section>
  )
}

/** Like `showServerErrors`, and a server message about the quiz lands under the quiz editor. */
export function showHsServerErrors<T extends FieldValues>(
  form: UseFormReturn<T>,
  error: unknown,
  fields: FieldPath<T>[],
  setQuizError: (message: string) => void,
) {
  const fieldErrors = error instanceof ApiFieldError ? error.fieldErrors : {}
  const quizMessage = fieldErrors.quiz?.[0]
  if (quizMessage) setQuizError(quizMessage)
  const otherMessage = fields.some((field) => fieldErrors[field]?.[0]) || fieldErrors.status?.[0]
  if (!quizMessage || otherMessage) showServerErrors(form, error, fields)
}
