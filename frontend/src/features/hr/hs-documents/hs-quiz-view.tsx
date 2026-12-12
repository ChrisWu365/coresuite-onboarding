import { Check } from 'lucide-react'
import { Card, CardHeader } from '@/components/ui/card'
import type { QuizQuestion } from './hs-quiz-rules'

type Props = Readonly<{ version: number | string; quiz: readonly QuizQuestion[] | null }>

/** The quiz card of the detail page: one version's questions, read only, the correct option ticked. Not shown without a quiz. */
export function HsQuizView({ version, quiz }: Props) {
  if (!quiz?.length) return null
  return (
    <Card aria-label="Quiz">
      <CardHeader
        title={`Quiz · version ${version}`}
        actions={<span className="text-[13px] text-muted-foreground">{quiz.length} {quiz.length === 1 ? 'question' : 'questions'}</span>}
      />
      <ol aria-label="Quiz questions" className="flex flex-col gap-3.5 px-5 py-4 text-sm">
        {quiz.map((question, index) => (
          <li key={`${index}-${question.text}`} className="flex flex-col gap-1.5">
            <p className="font-medium text-foreground">
              {index + 1}. {question.text}
            </p>
            <ul className="flex flex-col gap-1 pl-5">
              {question.options.map((option, optionIndex) => {
                const correct = optionIndex === Number(question.correctOptionIndex)
                return (
                  <li key={optionIndex} className={correct ? 'flex items-center gap-2 font-semibold text-success' : 'flex items-center gap-2 text-body'}>
                    {correct ? (
                      <Check className="size-4 flex-none" aria-hidden="true" />
                    ) : (
                      <span aria-hidden="true" className="flex w-4 flex-none justify-center">
                        ○
                      </span>
                    )}
                    <span>
                      {option}
                      {correct && <span className="sr-only"> (correct)</span>}
                    </span>
                  </li>
                )
              })}
            </ul>
          </li>
        ))}
      </ol>
    </Card>
  )
}
