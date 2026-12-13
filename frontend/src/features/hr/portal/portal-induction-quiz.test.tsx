import { fireEvent, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { quizItem, readItem } from '@/test/induction'
import { answer, doc, open, setupInductionPage, submitQuiz } from '@/test/induction-page'
import { token } from '@/test/portal'
import type { servePortal } from '@/test/portal'

vi.mock('@/auth/userManager')

const page = setupInductionPage()

describe('step 3, the quiz', () => {
  async function openQuiz(quiz: Parameters<typeof servePortal>[0]['quiz']) {
    const calls = await open({ quiz }, [quizItem])
    await screen.findByLabelText('Chiller safety page 1 of 1')
    page.scrolling.reachEnd('Chiller safety')
    await waitFor(() => expect(screen.getAllByRole<HTMLInputElement>('radio')[0]!.matches(':disabled')).toBe(false))
    return calls
  }

  it('AC-16.3 keeps Submit disabled until every question is answered', async () => {
    await openQuiz(() => ({ status: 200, body: {} }))

    answer(1, 'Yes')
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Submit answers' }).disabled).toBe(true)
    answer(2, '10 C')
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Submit answers' }).disabled).toBe(false)
  })

  it('AC-16.3 AC-25.10 on a fail shows the score and the wrong question numbers, keeps the form and retries at once', async () => {
    let attempt = 0
    const calls = await openQuiz((_body, versionId) => {
      attempt += 1
      expect(versionId).toBe('v-1')
      return attempt === 1
        ? { status: 200, body: { passed: false, correctCount: 1, questionCount: 2, wrongQuestionNumbers: [2], attempts: 1 } }
        : { status: 200, body: { passed: true, correctCount: 2, questionCount: 2, wrongQuestionNumbers: [], attempts: 2 } }
    })
    answer(1, 'Yes')
    answer(2, '10 C')

    submitQuiz()

    expect((await screen.findByRole('alert')).textContent).toBe('1 of 2 correct. Check question 2 and try again.')
    expect(document.body.textContent).not.toContain('0 to 4 C is correct')
    expect(calls.find((call) => call.path.endsWith('/quiz'))!.body).toEqual({ answers: [0, 1] })
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Submit answers' }).disabled).toBe(false)

    answer(2, '0 to 4 C')
    submitQuiz()

    expect(await doc('Chiller safety').findByText('Completed')).toBeTruthy()
    expect(calls.filter((call) => call.path.endsWith('/quiz'))).toHaveLength(2)
    expect(screen.queryByRole('button', { name: 'Submit answers' })).toBeNull()
  })

  it('AC-16.3 lists several wrong questions', async () => {
    await openQuiz(() => ({ status: 200, body: { passed: false, correctCount: 0, questionCount: 2, wrongQuestionNumbers: [1, 2], attempts: 1 } }))
    answer(1, 'No')
    answer(2, '10 C')

    submitQuiz()

    expect((await screen.findByRole('alert')).textContent).toBe('0 of 2 correct. Check questions 1 and 2 and try again.')
  })

  it('AC-16.5 shows the server field errors of a refused answer', async () => {
    await openQuiz(() => ({ status: 400, body: { title: 'x', errors: { answers: ['Answer every question.'] } } }))
    answer(1, 'Yes')
    answer(2, '10 C')

    submitQuiz()

    expect((await screen.findByRole('alert')).textContent).toBe('Answer every question.')
  })

  it('AC-16.10 explains a 403 no_induction and swaps in the expired page on a 403 expired', async () => {
    let reason = 'no_induction'
    await openQuiz(() => ({ status: 403, body: { title: 'x', reason } }))
    answer(1, 'Yes')
    answer(2, '10 C')

    submitQuiz()
    expect((await screen.findByRole('alert')).textContent).toContain('can no longer be completed')

    reason = 'expired'
    submitQuiz()
    expect(await screen.findByRole('heading', { name: 'Link expired for your security' })).toBeTruthy()
  })

  it('AC-16.3 AC-25.10 shows a generic message on a server error', async () => {
    await openQuiz(() => ({ status: 500 }))
    answer(1, 'Yes')
    answer(2, '10 C')

    submitQuiz()

    expect((await screen.findByRole('alert')).textContent).toBe('We could not check your answers. Please try again.')
  })
})

describe('step 3, a version without a quiz', () => {
  it('AC-16.4 confirms reading and marks the document completed', async () => {
    const calls = await open({ read: () => ({ status: 200, body: { ...readItem, completed: true } }) }, [readItem])
    await screen.findByLabelText('Fire plan page 1 of 1')
    page.scrolling.reachEnd('Fire plan')
    const button = await screen.findByRole<HTMLButtonElement>('button', { name: 'I have read this document' })
    await waitFor(() => expect(button.disabled).toBe(false))

    fireEvent.click(button)

    expect(await doc('Fire plan').findByText('Completed')).toBeTruthy()
    expect(calls.some((call) => call.path === `/api/public/candidates/${token}/induction/v-2/read`)).toBe(true)
  })

  it('AC-16.4 shows a refused confirmation and lets the candidate try again', async () => {
    await open({ read: () => ({ status: 500 }) }, [readItem])
    await screen.findByLabelText('Fire plan page 1 of 1')
    page.scrolling.reachEnd('Fire plan')
    const button = await screen.findByRole<HTMLButtonElement>('button', { name: 'I have read this document' })
    await waitFor(() => expect(button.disabled).toBe(false))

    fireEvent.click(button)

    expect((await screen.findByRole('alert')).textContent).toBe('We could not save that. Please try again.')
    await waitFor(() => expect(button.disabled).toBe(false))
  })
})
