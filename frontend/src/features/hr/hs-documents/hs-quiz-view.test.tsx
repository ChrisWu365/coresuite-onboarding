import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { quizOf } from './hs-document-fixtures'
import { HsQuizView } from './hs-quiz-view'

describe('AC-15.10 quiz view', () => {
  it('lists the questions in order and marks the correct option', () => {
    render(<HsQuizView quiz={[{ text: 'Exit?', options: ['Left', 'Right'], correctOptionIndex: 1 }, ...quizOf()]} />)
    expect(within(screen.getByRole('list', { name: 'Quiz' })).getAllByText(/^\d\. /)).toHaveLength(4)
    expect(screen.getByText('1. Exit?')).toBeTruthy()
    expect(screen.getByText('2. Question 1?')).toBeTruthy()
    expect(screen.getByText('Right').textContent).toContain('(correct)')
    expect(screen.getByText('Left').textContent).not.toContain('(correct)')
  })
})

describe('AC-15.9 version without a quiz', () => {
  it('shows "No quiz" for null and for an empty list', () => {
    const { rerender } = render(<HsQuizView quiz={null} />)
    expect(screen.getByText('No quiz')).toBeTruthy()
    rerender(<HsQuizView quiz={[]} />)
    expect(screen.getByText('No quiz')).toBeTruthy()
  })
})
