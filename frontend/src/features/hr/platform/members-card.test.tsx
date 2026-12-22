import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { dialogClosed, openDialog, refusal, servePlatform, fieldProblem } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const card = async () => within((await screen.findByRole('heading', { name: 'Members' })).closest('section')!)
const resetPath = '/api/platform/tenants/t-harbour/members/u-aroha.parata/two-factor-reset'
const openReset = () => openDialog('Reset two-factor for aroha.parata@example.com', 'Reset two-factor sign-in')

describe('platform members card', () => {
  it('AC-34.24 lists each member with role and two-factor state, marks the administrator "You", and offers the reset only where there is something to reset', async () => {
    servePlatform()
    renderApp('/platform/t-harbour')
    const members = await card()

    expect(await members.findByText('aroha.parata@example.com')).toBeTruthy()
    expect(members.getByText('3 members')).toBeTruthy()
    expect(members.getByText('You')).toBeTruthy()
    expect(members.getAllByText('Set up').every((badge) => badge.getAttribute('data-tone') === 'success')).toBe(true)
    expect(members.getByText('Not set up').getAttribute('data-tone')).toBe('neutral')
    // Set up and not the caller: one row. Not set up: nothing to reset. The caller's own row: never.
    expect(members.getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual(['Reset two-factor for aroha.parata@example.com'])
  })

  it('AC-34.24 shows an empty state for a company without members', async () => {
    servePlatform({ members: [] })
    renderApp('/platform/t-harbour')
    expect(await (await card()).findByText('No members yet')).toBeTruthy()
  })

  it('AC-34.24 keeps the page when the member list fails, and Retry reads it again', async () => {
    const api = servePlatform({ members: { status: 500, body: { title: 'Server error', status: 500 } } })
    renderApp('/platform/t-harbour')
    const members = await card()

    fireEvent.click(await members.findByRole('button', { name: 'Retry' }))

    await waitFor(() => expect(api.calls.filter((call) => call.path.endsWith('/members')).length).toBeGreaterThan(1))
    expect(screen.getByRole('heading', { name: 'Owner' })).toBeTruthy()
  })

  it('AC-34.24 asks for a reason, resets the second step, confirms, and reads the list again', async () => {
    const api = servePlatform()
    renderApp('/platform/t-harbour')
    await (await card()).findByText('aroha.parata@example.com')
    const dialog = await openReset()

    expect(dialog.getByText(/Their sessions end everywhere, in every company they belong to\./)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Reset two-factor' }))
    expect(await dialog.findByText('Give a reason.')).toBeTruthy()
    expect(api.writes()).toEqual([])

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: ' Lost phone and recovery codes ' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Reset two-factor' }))

    expect(await screen.findByText('Two-factor reset')).toBeTruthy()
    expect(screen.getByText('aroha.parata@example.com sets it up again at their next sign-in.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: resetPath, body: { reason: 'Lost phone and recovery codes' } }])
    await dialogClosed()
    await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET' && call.path.endsWith('/members')).length).toBe(2))
  })

  it('AC-34.24 shows a server refusal of the reason under the field', async () => {
    servePlatform({ writes: { [`POST ${resetPath}`]: fieldProblem({ reason: ['A reason is required.'] }) } })
    renderApp('/platform/t-harbour')
    await (await card()).findByText('aroha.parata@example.com')
    const dialog = await openReset()

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Lost phone' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Reset two-factor' }))

    expect(await dialog.findByText('A reason is required.')).toBeTruthy()
  })

  it('AC-34.24 keeps a 409 (nothing to reset) inside the dialog', async () => {
    servePlatform({ writes: { [`POST ${resetPath}`]: refusal(409, 'two_factor_not_set_up', { status: ['This member has not set up two-factor.'] }) } })
    renderApp('/platform/t-harbour')
    await (await card()).findByText('aroha.parata@example.com')
    const dialog = await openReset()

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Lost phone' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Reset two-factor' }))

    expect(await dialog.findByText('This member has not set up two-factor.')).toBeTruthy()
    expect(screen.queryByText('Two-factor reset')).toBeNull()
  })

  it('AC-34.24 Cancel closes the dialog without a request', async () => {
    const api = servePlatform()
    renderApp('/platform/t-harbour')
    await (await card()).findByText('aroha.parata@example.com')
    const dialog = await openReset()

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await dialogClosed()
    expect(api.writes()).toEqual([])
  })
})
