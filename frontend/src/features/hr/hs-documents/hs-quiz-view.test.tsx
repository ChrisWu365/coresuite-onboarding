import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { quizOf } from './hs-document-fixtures'
import { HsQuizView } from './hs-quiz-view'

describe('AC-15.10 quiz view', () => {
  it('lists the questions in order and marks the correct option', () => {
    render(<HsQuizView version={3} quiz={[{ text: 'Exit?', options: ['Left', 'Right'], correctOptionIndex: 1 }, ...quizOf()]} />)
    expect(within(screen.getByRole('list', { name: 'Quiz questions' })).getAllByText(/^\d\. /)).toHaveLength(4)
    expect(screen.getByText('1. Exit?')).toBeTruthy()
    expect(screen.getByText('2. Question 1?')).toBeTruthy()
    expect(screen.getByText('Right').parentElement?.textContent).toContain('(correct)')
    expect(screen.getByText('Left').parentElement?.textContent).not.toContain('(correct)')
  })

  it('AC-24.5 titles the card with the version and counts the questions', () => {
    render(<HsQuizView version={3} quiz={quizOf()} />)
    expect(screen.getByRole('heading', { name: 'Quiz · version 3' })).toBeTruthy()
    expect(screen.getByText('3 questions')).toBeTruthy()
  })
})

describe('AC-15.9 version without a quiz', () => {
  it('AC-24.5 shows nothing for null and for an empty list', () => {
    const { container, rerender } = render(<HsQuizView version={1} quiz={null} />)
    expect(container.textContent).toBe('')
    rerender(<HsQuizView version={1} quiz={[]} />)
    expect(container.textContent).toBe('')
  })
})
