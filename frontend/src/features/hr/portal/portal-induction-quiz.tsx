import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { inductionErrorMessage, listNumbers } from './induction-errors'
import { OptionTile } from './option-tile'
import { PortalApiError, type PortalBlock } from './portal-api'
import { submitQuiz, type InductionItem, type QuizResult } from './portal-induction-api'

/**
 * AC-16.1 / AC-16.3: one radio group per question. The server scores the answers; a fail shows the score and the
 * numbers of the wrong questions (never the correct options) and the candidate may submit again at once.
 */
export function InductionQuiz({
  token,
  item,
  enabled,
  onPassed,
  onBlock,
}: Readonly<{ token: string; item: InductionItem; enabled: boolean; onPassed: () => void; onBlock: (block: PortalBlock) => void }>) {
  const [answers, setAnswers] = useState<(number | undefined)[]>(() => item.questions.map(() => undefined))
  const [failed, setFailed] = useState<QuizResult>()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()
  const complete = answers.every((answer) => answer !== undefined)

  function choose(question: number, option: number) {
    setAnswers((current) => current.map((answer, index) => (index === question ? option : answer)))
  }

  async function submit() {
    setPending(true)
    setError(undefined)
    try {
      const result = await submitQuiz(token, item.versionId, answers as number[])
      if (result.passed) onPassed()
      else setFailed(result)
    } catch (caught) {
      if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
      else setError(inductionErrorMessage(caught, 'We could not check your answers. Please try again.'))
    }
    setPending(false)
  }

  return (
    <form
      aria-label={`Quiz for ${item.title}`}
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        event.preventDefault()
        if (enabled && complete && !pending) void submit()
      }}
    >
      {!enabled && <p className="text-sm text-body">Scroll to the end of the document to unlock its quiz.</p>}
      {item.questions.map((question, index) => (
        <fieldset key={question.text + index} disabled={!enabled || pending} className="flex min-w-0 flex-col gap-2">
          <legend className="mb-2 font-semibold text-foreground">{`${index + 1}. ${question.text}`}</legend>
          {question.options.map((option, optionIndex) => (
            <OptionTile
              key={option + optionIndex}
              name={`${item.versionId}-${index}`}
              checked={answers[index] === optionIndex}
              onChange={() => choose(index, optionIndex)}
            >
              {option}
            </OptionTile>
          ))}
        </fieldset>
      ))}
      {failed && (
        <p role="alert" className="rounded-card border border-warning-border bg-warning-soft p-3 text-sm text-warning">
          {Number(failed.correctCount)} of {Number(failed.questionCount)} correct. Check question
          {failed.wrongQuestionNumbers.length === 1 ? '' : 's'} {listNumbers(failed.wrongQuestionNumbers.map(Number))} and try again.
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      <Button type="submit" size="lg" className="w-full" disabled={!enabled || !complete || pending}>
        {pending ? 'Checking…' : 'Submit answers'}
      </Button>
    </form>
  )
}
