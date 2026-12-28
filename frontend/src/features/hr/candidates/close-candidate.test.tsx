import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { click, open } from '@/test/candidate-detail'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import type { CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function openDialog(status: CandidateStatus = 'Invited', write?: Parameters<typeof serveDetail>[1]) {
  const api = await open(status, write)
  click('Close candidate')
  return { api, dialog: within(await screen.findByRole('dialog', { name: 'Close candidate' })) }
}
const reason = (dialog: Pick<typeof screen, 'getByLabelText' | 'getByRole'>, value: string) =>
  fireEvent.change(dialog.getByLabelText('Reason'), { target: { value } })
const confirm = (dialog: Pick<typeof screen, 'getByLabelText' | 'getByRole'>) => fireEvent.click(dialog.getByRole('button', { name: 'Close candidate' }))

describe('close candidate', () => {
  it.each<CandidateStatus>(['Invited', 'PendingReview', 'ContractReady'])('AC-46.1 posts the reason from %s', async (status) => {
    const { api, dialog } = await openDialog(status)

    reason(dialog, 'Took another job.')
    confirm(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/close`)
    expect(api.writes()[0]!.body).toEqual({ reason: 'Took another job.' })
  })

  it('AC-46.13 warns what not to write and says what closing does', async () => {
    const { dialog } = await openDialog('ContractReady')

    expect(dialog.getByText(/Do not write health, identity or bank details/)).toBeTruthy()
    expect(dialog.getByText(/they are not told by email/)).toBeTruthy()
    expect(dialog.getByText('The agreement that was made but not signed is cancelled. The file is kept.')).toBeTruthy()
  })

  it('AC-46.3 does not mention an agreement when there is none', async () => {
    const { dialog } = await openDialog('Invited')

    expect(dialog.queryByText(/not signed is cancelled/)).toBeNull()
  })

  it.each([
    ['', 'Reason is required.'],
    ['   ', 'Reason is required.'],
    ['x'.repeat(1001), 'Reason must be at most 1000 characters.'],
  ])('AC-46.2 refuses the reason "%s" without a request', async (value, message) => {
    const { api, dialog } = await openDialog()

    reason(dialog, value)
    confirm(dialog)

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    expect(api.writes()).toHaveLength(0)
  })

  it.each([' Took another job. ', 'x'.repeat(1000)])('AC-46.1 sends the reason as typed: "%s"', async (value) => {
    const { api, dialog } = await openDialog()

    reason(dialog, value)
    confirm(dialog)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ reason: value })
  })

  it('AC-46.2 shows the server message under the reason', async () => {
    const { dialog } = await openDialog('Invited', () => ({ status: 400, body: { title: 'Bad', errors: { reason: ['Server says no.'] } } }))

    reason(dialog, 'x')
    confirm(dialog)

    expect(await dialog.findByText('Server says no.')).toBeTruthy()
    expect(dialog.getByLabelText('Reason').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-46.14 on a 409 closes the dialog, shows the message and refreshes', async () => {
    const api = serveDetail(detailOf({ status: 'Invited' }), () => {
      api.set(detailOf({ status: 'ContractSigned' }))
      return { status: 409, body: { title: 'Conflict', errors: { status: ['The candidate has signed.'] } } }
    })
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    click('Close candidate')
    const dialog = within(await screen.findByRole('dialog'))

    reason(dialog, 'x')
    confirm(dialog)

    expect((await screen.findByRole('alert')).textContent).toBe('The candidate has signed.')
    expect(screen.queryByRole('dialog')).toBeNull()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Close candidate' })).toBeNull())
  })

  it('AC-46.1 Keep open sends nothing', async () => {
    const { api, dialog } = await openDialog()

    fireEvent.click(dialog.getByRole('button', { name: 'Keep open' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })

  it.each<CandidateStatus>(['ContractSigned', 'ReadyForActivation', 'Active', 'Closed'])('AC-46.14 is not offered for %s', async (status) => {
    await open(status)

    expect(screen.queryByRole('button', { name: 'Close candidate' })).toBeNull()
  })

  it('AC-46.31 is not offered without candidates.manage', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== 'candidates.manage'))
    await open('Invited')

    expect(screen.queryByRole('button', { name: /Close candidate|Correct details/ })).toBeNull()
  })

  it('AC-46.6 a closed candidate shows the reason and offers no action or progress; documents can still be uploaded', async () => {
    serveDetail(detailOf({ status: 'Closed', reviewNote: 'Took another job.' }))
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.getByText('This candidate is closed')).toBeTruthy()
    expect(screen.getByText('Reason: Took another job.')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Actions' })).queryAllByRole('button')).toHaveLength(0)
    expect(screen.getByRole('button', { name: 'Upload' })).toBeTruthy()
    expect(screen.queryByRole('list', { name: 'Onboarding progress' })).toBeNull()
  })
})
