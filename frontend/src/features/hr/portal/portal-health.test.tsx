import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { completeForm, next, serveWizard, token } from '@/test/portal'
import { emptyOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const questions = [
  'Do you have a communicable illness or infectious disease?',
  'Do you have a skin condition that could affect food handling?',
  'Do you have any allergies?',
  'Are you fit to work in chiller or cold-storage areas?',
  'Are you able to do manual lifting?',
]
const group = (name: string) => within(screen.getByRole('group', { name }))
const answer = (question: string, choice: 'Yes' | 'No') => fireEvent.click(group(question).getByLabelText(choice))
const details = (question: string, text: string) => fireEvent.change(group(question).getByRole('textbox'), { target: { value: text } })

async function open(extra: Parameters<typeof serveWizard>[1] = {}, over: Partial<typeof completeForm> = {}) {
  const wizard = serveWizard({ ...completeForm, onboarding: emptyOnboarding, completedSteps: ['Identity', 'RightToWork', 'TaxAndBank'], ...over }, extra)
  renderApp(`/onboard/${token}`)
  await screen.findByText('Health declarations')
  return wizard
}

describe('the health step', () => {
  it('AC-10.15 asks the five questions and needs an answer to each', async () => {
    const wizard = await open()
    expect(questions.every((question) => screen.getByRole('group', { name: question }))).toBe(true)

    next()

    expect(await screen.findAllByText('Answer yes or no.')).toHaveLength(5)
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.15 asks for details only after an answer, and requires them where a follow-up is needed', async () => {
    const wizard = await open()
    expect(screen.queryAllByRole('textbox')).toHaveLength(0)
    answer(questions[0]!, 'No')
    answer(questions[1]!, 'No')
    answer(questions[2]!, 'Yes')
    answer(questions[3]!, 'No')
    answer(questions[4]!, 'Yes')
    expect(group(questions[0]!).getByText('Details (optional)')).toBeTruthy()
    expect(group(questions[2]!).getByText('Please give details')).toBeTruthy()

    next()

    expect(await screen.findAllByText('Give details for this answer.')).toHaveLength(2)
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.15 never blocks on the answer itself: saves with the details and opens the review', async () => {
    const wizard = await open()
    answer(questions[0]!, 'No')
    answer(questions[1]!, 'No')
    answer(questions[2]!, 'Yes')
    details(questions[2]!, '  Peanuts  ')
    answer(questions[3]!, 'No')
    details(questions[3]!, 'Cold triggers asthma')
    answer(questions[4]!, 'Yes')
    wizard.state.form = { ...completeForm }

    next()

    expect(await screen.findByText('Review your details')).toBeTruthy()
    expect(wizard.saves()[0]!.path).toBe(`/api/public/candidates/${token}/health`)
    expect(wizard.saves()[0]!.body).toEqual({
      communicableIllness: { yes: false, details: null },
      skinCondition: { yes: false, details: null },
      allergies: { yes: true, details: 'Peanuts' },
      chillerFitness: { yes: false, details: 'Cold triggers asthma' },
      manualLifting: { yes: true, details: null },
    })
  })

  it('AC-10.15 shows the server message under the details it names', async () => {
    await open({ step: () => ({ status: 400, body: { errors: { 'allergies.details': ['Give details for this answer.'] } } }) })
    answer(questions[0]!, 'No')
    answer(questions[1]!, 'No')
    answer(questions[2]!, 'No')
    answer(questions[3]!, 'Yes')
    answer(questions[4]!, 'Yes')

    next()

    expect(await group(questions[2]!).findByText('Give details for this answer.')).toBeTruthy()
  })

  it('AC-10.5 shows the saved answers again', async () => {
    await open({}, { onboarding: completeForm.onboarding })

    expect(group(questions[2]!).getByLabelText<HTMLInputElement>('Yes').checked).toBe(true)
    expect(group(questions[2]!).getByRole<HTMLTextAreaElement>('textbox').value).toBe('Peanuts')
    expect(group(questions[0]!).getByLabelText<HTMLInputElement>('No').checked).toBe(true)
  })
})
