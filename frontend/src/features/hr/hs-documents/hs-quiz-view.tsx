import { Check } from 'lucide-react'
import type { QuizQuestion } from './hs-quiz-rules'

/** The quiz of one version, read only: questions in order, the correct option marked. */
export function HsQuizView({ quiz }: Readonly<{ quiz: readonly QuizQuestion[] | null }>) {
  if (!quiz?.length) return <p className="text-sm text-muted-foreground">No quiz</p>
  return (
    <ol aria-label="Quiz" className="flex flex-col gap-3 text-sm">
      {quiz.map((question, index) => (
        <li key={`${index}-${question.text}`} className="flex flex-col gap-1">
          <p className="font-medium text-foreground">
            {index + 1}. {question.text}
          </p>
          <ul className="flex flex-col gap-0.5 pl-5">
            {question.options.map((option, optionIndex) => {
              const correct = optionIndex === Number(question.correctOptionIndex)
              return (
                <li key={option} className={correct ? 'flex items-center gap-1 font-medium text-success' : 'text-body'}>
                  {correct && <Check className="size-4" aria-hidden="true" />}
                  {option}
                  {correct && <span className="sr-only"> (correct)</span>}
                </li>
              )
            })}
          </ul>
        </li>
      ))}
    </ol>
  )
}
