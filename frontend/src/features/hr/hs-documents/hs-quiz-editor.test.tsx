import { fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { HsQuizEditor } from './hs-quiz-editor'
import { draftFrom, emptyQuiz, type QuizDraft } from './hs-quiz-rules'

let latest: QuizDraft[] = []

function Harness({ initial = emptyQuiz() }: Readonly<{ initial?: QuizDraft[] }>) {
  const [value, setValue] = useState(initial)
  const change = (next: QuizDraft[]) => {
    latest = next
    setValue(next)
  }
  return <HsQuizEditor value={value} onChange={change} />
}

const texts = (question: number) => latest[question]!.options.map((option) => option.text)
const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))

describe('AC-15.6 quiz editor', () => {
  it('starts with 3 questions of 2 options and allows at most 5 questions', () => {
    render(<Harness />)
    expect(screen.getAllByLabelText(/^Question \d text$/)).toHaveLength(3)
    click('Add question')
    click('Add question')
    expect(screen.getAllByLabelText(/^Question \d text$/)).toHaveLength(5)
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Add question' }).disabled).toBe(true)
  })

  it('allows at least 3 questions', () => {
    render(<Harness />)
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Remove question 1' }).disabled).toBe(true)
    click('Add question')
    click('Remove question 1')
    expect(screen.getAllByLabelText(/^Question \d text$/)).toHaveLength(3)
  })

  it('keeps 2 to 5 options per question', () => {
    render(<Harness />)
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Remove question 1 option 1' }).disabled).toBe(true)
    for (let i = 0; i < 3; i++) click('Add option to question 1')
    expect(screen.getAllByLabelText(/^Question 1 option \d$/)).toHaveLength(5)
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Add option to question 1' }).disabled).toBe(true)
  })

  it('marks exactly one correct option with a radio', () => {
    render(<Harness />)
    fireEvent.click(screen.getByLabelText('Question 1 option 2 is correct'))
    expect(latest[0]!.correctOptionIndex).toBe(1)
    expect(screen.getByLabelText<HTMLInputElement>('Question 1 option 1 is correct').checked).toBe(false)
  })

  it('keeps the same option marked when an earlier option is removed, and moves the mark to the first when it is removed', () => {
    render(
      <Harness
        initial={[
          ...draftFrom([
            { text: 'Q', options: ['a', 'b', 'c'], correctOptionIndex: 2 },
            { text: 'Q', options: ['a', 'b', 'c'], correctOptionIndex: 1 },
          ]),
          emptyQuiz()[0]!,
        ]}
      />,
    )
    click('Remove question 1 option 1')
    expect(texts(0)).toEqual(['b', 'c'])
    expect(latest[0]!.correctOptionIndex).toBe(1)
    click('Remove question 2 option 2')
    expect(texts(1)).toEqual(['a', 'c'])
    expect(latest[1]!.correctOptionIndex).toBe(0)
  })

  it('edits the question text and option text', () => {
    render(<Harness />)
    fireEvent.change(screen.getByLabelText('Question 2 text'), { target: { value: 'Hi' } })
    fireEvent.change(screen.getByLabelText('Question 2 option 2'), { target: { value: 'Yo' } })
    expect(latest[1]!.text).toBe('Hi')
    expect(texts(1)).toEqual(['', 'Yo'])
  })
})
