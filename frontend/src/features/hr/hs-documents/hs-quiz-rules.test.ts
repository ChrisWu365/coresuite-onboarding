import { describe, expect, it } from 'vitest'
import { draftFrom, emptyQuiz, newOption, toPayload, validateQuiz, type QuizDraft } from './hs-quiz-rules'

type Over = Partial<Omit<QuizDraft, 'options'>> & { options?: string[] }
const question = ({ options = ['Left', 'Right'], ...over }: Over = {}): QuizDraft => ({
  id: 'q',
  text: 'Where is the exit?',
  options: options.map((text) => newOption(text)),
  correctOptionIndex: 0,
  ...over,
})
const quiz = (count = 3, over: Over = {}) => Array.from({ length: count }, () => question(over))

describe('AC-15.6 quiz rules', () => {
  it('accepts 3 to 5 valid questions', () => {
    expect(validateQuiz(quiz(3))).toBeUndefined()
    expect(validateQuiz(quiz(5))).toBeUndefined()
  })

  it('rejects fewer than 3 and more than 5 questions', () => {
    expect(validateQuiz(quiz(2))).toBe('A quiz has 3 to 5 questions.')
    expect(validateQuiz(quiz(6))).toBe('A quiz has 3 to 5 questions.')
  })

  it('rejects a blank or over-long question text, naming the question', () => {
    expect(validateQuiz([question(), question({ text: '   ' }), question()])).toBe('Question 2: the text must be 1 to 500 characters.')
    expect(validateQuiz([question({ text: 'x'.repeat(501) }), question(), question()])).toContain('Question 1')
    expect(validateQuiz(quiz(3, { text: ` ${'x'.repeat(500)} ` }))).toBeUndefined()
  })

  it('rejects fewer than 2 and more than 5 options', () => {
    expect(validateQuiz(quiz(3, { options: ['Only'] }))).toBe('Question 1: it needs 2 to 5 options.')
    expect(validateQuiz(quiz(3, { options: ['a', 'b', 'c', 'd', 'e', 'f'] }))).toBe('Question 1: it needs 2 to 5 options.')
    expect(validateQuiz(quiz(3, { options: ['a', 'b', 'c', 'd', 'e'] }))).toBeUndefined()
  })

  it('rejects a blank or over-long option', () => {
    expect(validateQuiz(quiz(3, { options: ['a', ' '] }))).toBe('Question 1: each option must be 1 to 200 characters.')
    expect(validateQuiz(quiz(3, { options: ['a', 'x'.repeat(201)] }))).toContain('each option')
  })

  it('rejects options that repeat ignoring case and surrounding spaces', () => {
    expect(validateQuiz(quiz(3, { options: ['Yes', ' yes '] }))).toBe('Question 1: the options must be different from each other.')
  })

  it('rejects a correct index outside the options', () => {
    expect(validateQuiz(quiz(3, { correctOptionIndex: 2 }))).toBe('Question 1: mark exactly one correct option.')
    expect(validateQuiz(quiz(3, { correctOptionIndex: -1 }))).toContain('correct option')
  })

  it('builds the payload with trimmed text and options', () => {
    expect(toPayload([question({ text: ' Q ', options: [' a ', 'b'] })])).toEqual([{ text: 'Q', options: ['a', 'b'], correctOptionIndex: 0 }])
  })

  it('starts empty with 3 blank questions, or from a copy of a stored quiz', () => {
    expect(emptyQuiz()).toHaveLength(3)
    expect(draftFrom(null)).toHaveLength(3)
    const stored = [{ text: 'Q', options: ['a', 'b'], correctOptionIndex: '1' }]
    const copy = draftFrom(stored)
    expect(copy[0]).toMatchObject({ text: 'Q', correctOptionIndex: 1 })
    expect(copy[0]!.options.map((option) => option.text)).toEqual(['a', 'b'])
    expect(new Set(copy[0]!.options.map((option) => option.id)).size).toBe(2)
    expect(toPayload(copy)).toEqual([{ text: 'Q', options: ['a', 'b'], correctOptionIndex: 1 }])
  })
})
