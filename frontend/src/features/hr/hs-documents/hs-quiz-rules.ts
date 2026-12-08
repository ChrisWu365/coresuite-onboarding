import type { components } from '@/api/schema'

/**
 * Client-side mirror of the quiz rules (AC-15.6). The server owns them: `HsDocuments/HsQuiz.cs` (`HsQuiz.Create`)
 * re-checks everything, this only saves a round trip.
 */
export type QuizQuestion = components['schemas']['HsQuizQuestionResponse']
/** The editor's working copy: the same shape with a real number index. */
export type DraftOption = Readonly<{ id: string; text: string }>
/** `id`s are client-side only (stable React keys while questions and options are added and removed); `toPayload` strips them. */
export type QuizDraft = Readonly<{ id: string; text: string; options: readonly DraftOption[]; correctOptionIndex: number }>

export const minQuestions = 3
export const maxQuestions = 5
export const minOptions = 2
export const maxOptions = 5
const maxQuestionLength = 500
const maxOptionLength = 200

let sequence = 0
const nextId = () => `draft-${++sequence}`

export const newOption = (text = ''): DraftOption => ({ id: nextId(), text })
export const emptyQuestion = (): QuizDraft => ({ id: nextId(), text: '', options: [newOption(), newOption()], correctOptionIndex: 0 })
export const emptyQuiz = (): QuizDraft[] => Array.from({ length: minQuestions }, emptyQuestion)

/** A copy of a stored quiz as the editor's starting point (a new version starts from the current one). */
export function draftFrom(quiz: readonly QuizQuestion[] | null | undefined): QuizDraft[] {
  if (!quiz?.length) return emptyQuiz()
  return quiz.map((q) => ({ id: nextId(), text: q.text, options: q.options.map((option) => newOption(option)), correctOptionIndex: Number(q.correctOptionIndex) }))
}

/** The first problem of a quiz (naming the question), or undefined when it is valid. */
export function validateQuiz(quiz: readonly QuizDraft[]): string | undefined {
  if (quiz.length < minQuestions || quiz.length > maxQuestions) return `A quiz has ${minQuestions} to ${maxQuestions} questions.`
  for (const [index, question] of quiz.entries()) {
    const label = `Question ${index + 1}`
    const text = question.text.trim()
    if (text.length < 1 || text.length > maxQuestionLength) return `${label}: the text must be 1 to ${maxQuestionLength} characters.`
    if (question.options.length < minOptions || question.options.length > maxOptions) {
      return `${label}: it needs ${minOptions} to ${maxOptions} options.`
    }
    const options = question.options.map((option) => option.text.trim())
    if (options.some((option) => option.length < 1 || option.length > maxOptionLength)) {
      return `${label}: each option must be 1 to ${maxOptionLength} characters.`
    }
    if (new Set(options.map((option) => option.toLowerCase())).size !== options.length) {
      return `${label}: the options must be different from each other.`
    }
    if (!Number.isInteger(question.correctOptionIndex) || question.correctOptionIndex < 0 || question.correctOptionIndex >= options.length) {
      return `${label}: mark exactly one correct option.`
    }
  }
  return undefined
}

/** The quiz as sent: trimmed text. */
export const toPayload = (quiz: readonly QuizDraft[]): QuizQuestion[] =>
  quiz.map((q) => ({ text: q.text.trim(), options: q.options.map((option) => option.text.trim()), correctOptionIndex: q.correctOptionIndex }))
