import { focusManager } from '@tanstack/react-query'
import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { nzToday } from '@/features/hr/shared/nz-today'
import { click } from '@/test/candidate-detail'
import { detailId, detailOf } from '@/test/candidates'
import { choose, fill, openCloseDialog, send, signedDetail } from '@/test/closing'
import type { CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const refusal = (errors: Record<string, string[]>, status = 400) => ({ status, body: { title: 'Refused', errors } })
const outcomes = ['The candidate withdrew', 'A condition of the offer was not met', 'Entered in error or duplicate']
const options = (select: HTMLElement) => within(select).getAllByRole('option').map((option) => option.textContent)
const dateRange = 'The date must be between the day they signed (11 Jan 2020) and today.'

describe('closing a candidate who has signed', () => {
  it.each<CandidateStatus>(['ContractSigned', 'ReadyForActivation'])('AC-46.7 asks what happened from %s, with nothing preselected', async (status) => {
    const { api, dialog } = await openCloseDialog(signedDetail(status))

    expect(dialog.getAllByRole<HTMLInputElement>('radio').map((radio) => [radio.parentElement!.textContent, radio.checked])).toEqual(
      outcomes.map((label) => [label, false]),
    )
    expect(dialog.queryByRole('textbox')).toBeNull()
    send(dialog)

    expect((await dialog.findByRole('alert')).textContent).toBe('Choose what happened.')
    const group = dialog.getByRole('radiogroup', { name: 'What happened?' })
    expect(group.getAttribute('aria-invalid')).toBe('true')
    expect(group.getAttribute('aria-describedby')).toContain('close-outcome-error')
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-46.11 AC-49.4 says what closing does and does not do', async () => {
    const { dialog } = await openCloseDialog()

    expect(dialog.getByText(/It does not end a signed agreement\./)).toBeTruthy()
    expect(dialog.getByText('If none of these is true, do not close the candidate here.')).toBeTruthy()
    expect(dialog.getByText(/they are not told by email: tell them yourself/).textContent).toContain('Send copies if they ask.')
    expect(dialog.queryByText(/agreement (ends|ended|is cancelled)/i)).toBeNull()
  })

  it('AC-46.8 needs the date and the way, with the date between the signing day and today', async () => {
    const { api, dialog } = await openCloseDialog()
    choose(dialog, 'The candidate withdrew')
    send(dialog)

    expect(await dialog.findByText(dateRange)).toBeTruthy()
    expect(dialog.getByText('Choose how they told you.')).toBeTruthy()
    const date = dialog.getByLabelText('Date they told you')
    expect(date.getAttribute('aria-invalid')).toBe('true')
    expect(date.getAttribute('aria-describedby')).toBe('close-told-on-error')
    for (const refused of ['2020-01-10', '2999-01-01']) {
      fill(dialog, 'Date they told you', refused)
      send(dialog)
      expect(await dialog.findByText(dateRange)).toBeTruthy()
    }
    expect(api.writes()).toHaveLength(0)
  })

  it.each(['2020-01-11', nzToday()])('AC-46.8 posts only the withdrawal fields for %s', async (day) => {
    const { api, dialog } = await openCloseDialog()
    choose(dialog, 'The candidate withdrew')
    fill(dialog, 'Date they told you', day)
    fill(dialog, 'How they told you', 'Phone')
    fill(dialog, 'Note (optional)', '   ')
    send(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/close`)
    expect(api.writes()[0]!.body).toEqual({ outcome: 'Withdrew', toldOn: day, toldBy: 'Phone' })
  })

  it('AC-49.10 has no earliest day without a signature', async () => {
    const { api, dialog } = await openCloseDialog(detailOf({ status: 'ReadyForActivation' }))
    choose(dialog, 'The candidate withdrew')
    fill(dialog, 'Date they told you', '2001-02-03')
    fill(dialog, 'How they told you', 'Letter')
    send(dialog)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
  })

  it('AC-46.9 needs a condition, and a note naming another one', async () => {
    const { api, dialog } = await openCloseDialog()
    choose(dialog, 'A condition of the offer was not met')
    const condition = dialog.getByLabelText('Condition')
    expect(options(condition)).toEqual(['Choose', 'Right to work', 'H&S induction not completed', 'Another condition in the agreement'])
    expect(condition.getAttribute('aria-describedby')).toBe('close-condition-hint')
    send(dialog)
    expect(await dialog.findByText('Choose a condition.')).toBeTruthy()

    fill(dialog, 'Condition', 'Other')
    send(dialog)
    expect(await dialog.findByText('Name the condition.')).toBeTruthy()
    fill(dialog, 'Which condition', 'Forklift licence')
    send(dialog)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ outcome: 'ConditionNotMet', condition: 'Other', note: 'Forklift licence' })
  })

  it('AC-46.9 does not offer the induction once it is signed', async () => {
    const { dialog } = await openCloseDialog(signedDetail('ReadyForActivation'))
    choose(dialog, 'A condition of the offer was not met')

    expect(options(dialog.getByLabelText('Condition'))).not.toContain('H&S induction not completed')
  })

  it('AC-46.9 AC-49.10 offers the induction for a candidate ready for activation who never signed one', async () => {
    const { dialog } = await openCloseDialog(signedDetail('ReadyForActivation', { signature: null, induction: null }))
    choose(dialog, 'A condition of the offer was not met')

    expect(options(dialog.getByLabelText('Condition'))).toContain('H&S induction not completed')
  })

  it('AC-46.10 AC-49.2 needs a note of at most 500 characters for an error, and sends nothing else', async () => {
    const { api, dialog } = await openCloseDialog()
    choose(dialog, 'Entered in error or duplicate')
    send(dialog)
    expect(await dialog.findByText('Say what was wrong.')).toBeTruthy()
    fill(dialog, 'What was wrong', 'x'.repeat(501))
    send(dialog)
    expect(await dialog.findByText('The note must be at most 500 characters.')).toBeTruthy()
    expect(dialog.getByLabelText('What was wrong').getAttribute('aria-describedby')).toBe('close-note-hint close-note-error')
    expect(api.writes()).toHaveLength(0)

    fill(dialog, 'What was wrong', 'x'.repeat(500))
    send(dialog)
    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ outcome: 'EnteredInError', note: 'x'.repeat(500) })
  })

  it('AC-49.2 changing the outcome clears the note and the errors, and leaves its fields out of the request', async () => {
    const { api, dialog } = await openCloseDialog()
    choose(dialog, 'The candidate withdrew')
    fill(dialog, 'Date they told you', '2020-02-01')
    fill(dialog, 'Note (optional)', 'Moving away')
    send(dialog)
    expect(await dialog.findByText('Choose how they told you.')).toBeTruthy()

    choose(dialog, 'Entered in error or duplicate')

    await waitFor(() => expect(dialog.queryByRole('alert')).toBeNull())
    expect(dialog.getByLabelText<HTMLTextAreaElement>('What was wrong').value).toBe('')
    fill(dialog, 'What was wrong', 'Twice')
    send(dialog)
    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ outcome: 'EnteredInError', note: 'Twice' })
  })

  it('AC-49.2 shows the server messages under their fields', async () => {
    const { dialog } = await openCloseDialog(signedDetail(), () => refusal({ toldOn: ['Too early.'], note: ['Too long.'] }))
    choose(dialog, 'The candidate withdrew')
    fill(dialog, 'Date they told you', '2020-02-01')
    fill(dialog, 'How they told you', 'Email')
    send(dialog)

    expect(await dialog.findByText('Too early.')).toBeTruthy()
    expect(dialog.getByText('Too long.')).toBeTruthy()
    expect(dialog.getByLabelText('Date they told you').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-49.3 drops the induction choice when it was signed meanwhile, and keeps the rest', async () => {
    const { api, dialog } = await openCloseDialog(signedDetail(), () => {
      api.set(signedDetail('ReadyForActivation'))
      return refusal({ condition: ['The candidate has signed the H&S induction. Choose another condition.'] })
    })
    choose(dialog, 'A condition of the offer was not met')
    fill(dialog, 'Condition', 'HsInduction')
    fill(dialog, 'Note (optional)', 'Not done in time')
    send(dialog)

    expect(await dialog.findByText('The candidate has signed the H&S induction. Choose another condition.')).toBeTruthy()
    const condition = dialog.getByLabelText<HTMLSelectElement>('Condition')
    await waitFor(() => expect(options(condition)).not.toContain('H&S induction not completed'))
    expect(condition.value).toBe('')
    expect(dialog.getByLabelText<HTMLTextAreaElement>('Note (optional)').value).toBe('Not done in time')
    send(dialog)
    expect(await dialog.findByText('Choose a condition.')).toBeTruthy()
    expect(api.writes()).toHaveLength(1)
  })

  it.each(['The candidate was activated.', 'The candidate is already closed.'])('AC-49.3 closes on a 409 and shows "%s"', async (message) => {
    const { api, dialog } = await openCloseDialog(signedDetail(), () => {
      api.set(signedDetail('Closed'))
      return refusal({ status: [message] }, 409)
    })
    choose(dialog, 'Entered in error or duplicate')
    fill(dialog, 'What was wrong', 'Twice')
    send(dialog)

    expect((await screen.findByRole('alert')).textContent).toBe(message)
    expect(screen.queryByRole('dialog')).toBeNull()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Close candidate' })).toBeNull())
  })

  it('AC-49.3 keeps the reason dialog when the candidate signs, and says so after the refusal', async () => {
    const { api, dialog } = await openCloseDialog(detailOf({ status: 'ContractReady' }), () =>
      refusal({ outcome: ['The candidate has signed the agreement. Choose what happened.'] }),
    )
    fill(dialog, 'Reason', 'No show')
    api.set(signedDetail())
    const reads = api.calls.length
    focusManager.setFocused(false)
    focusManager.setFocused(true)
    await waitFor(() => expect(api.calls.length).toBeGreaterThan(reads))
    await waitFor(() => expect(dialog.queryByText(/not signed is cancelled/)).toBeNull())
    expect(dialog.getByLabelText<HTMLTextAreaElement>('Reason').value).toBe('No show')
    expect(dialog.queryByRole('radio')).toBeNull()
    send(dialog)

    expect((await screen.findByRole('alert')).textContent).toContain('The candidate has signed the agreement')
    expect(screen.getByRole('alert').textContent).toContain('Nothing was closed. Choose “Close candidate” again and say what happened.')
    expect(screen.queryByRole('dialog')).toBeNull()

    click('Close candidate')
    expect(await screen.findByRole('radiogroup', { name: 'What happened?' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
    focusManager.setFocused(undefined)
  })
})
