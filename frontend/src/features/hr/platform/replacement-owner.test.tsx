import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { company, dialogClosed, fieldProblem, harbour, openDialog, owners, refusal, replacement, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const ownerCard = () => within(screen.getByRole('heading', { name: 'Owner' }).closest('section')!)
const invitePath = '/api/platform/tenants/t-harbour/owner-invitation'
const replacementDialog = () => openDialog('Invite a replacement owner', 'Invite a replacement owner')

function fillAndSend(dialog: Awaited<ReturnType<typeof replacementDialog>>, email = 'dana.lee@example.com', reason = 'The only owner has left') {
  fireEvent.change(dialog.getByLabelText('Email'), { target: { value: email } })
  fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: reason } })
  fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))
}

describe('replacement owner', () => {
  it('AC-34.17 invites a replacement while the company has owners: the email and a required reason are sent, and the invitation shows as pending', async () => {
    const api = servePlatform()
    renderApp('/platform/t-harbour')
    const dialog = await replacementDialog()

    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))
    expect(await dialog.findByText('Enter an email address.')).toBeTruthy()
    expect(dialog.getByText('Give a reason.')).toBeTruthy()
    expect(api.writes()).toEqual([])

    fillAndSend(dialog, ' dana.lee@example.com ', ' The only owner has left ')

    expect(await screen.findByText('Replacement invitation sent')).toBeTruthy()
    expect(screen.getByText('Its owners were told by email.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: invitePath, body: { email: 'dana.lee@example.com', reason: 'The only owner has left' } }])
    await dialogClosed()
    expect(await ownerCard().findByText('dana.lee@example.com')).toBeTruthy()
    expect(ownerCard().getByRole('button', { name: 'Resend' })).toBeTruthy()
    expect(ownerCard().getByText('This company has an owner. Its owners invite and manage members.')).toBeTruthy()
  })

  it('AC-34.17 puts a refusal of the reason under the field', async () => {
    servePlatform({ writes: { [`POST ${invitePath}`]: fieldProblem({ reason: ['A reason is required.'] }) } })
    renderApp('/platform/t-harbour')
    const dialog = await replacementDialog()

    fillAndSend(dialog)

    expect(await dialog.findByText('A reason is required.')).toBeTruthy()
  })

  it('AC-34.17 says so under the email when the address is already a member, or an owner invitation is already open', async () => {
    servePlatform({ writes: { [`POST ${invitePath}`]: refusal(409, 'already_member', { status: ['This person is already a member.'] }) } })
    renderApp('/platform/t-harbour')
    const dialog = await replacementDialog()

    fillAndSend(dialog)

    expect(await dialog.findByText('This person is already a member.')).toBeTruthy()
    expect(dialog.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-34.17 says the email could not be sent and that nothing was saved', async () => {
    servePlatform({ writes: { [`POST ${invitePath}`]: { status: 502, body: { title: 'Bad Gateway', status: 502, detail: 'Resend refused the access key. Check RESEND_API_KEY on the server.' } } } })
    renderApp('/platform/t-harbour')
    const dialog = await replacementDialog()

    fillAndSend(dialog)

    await dialogClosed()
    expect(await ownerCard().findByText('The invitation email could not be sent')).toBeTruthy()
    expect(ownerCard().getByText('Resend refused the access key. Check RESEND_API_KEY on the server. Nothing was saved.')).toBeTruthy()
    expect(screen.queryByText('Replacement invitation sent')).toBeNull()
  })

  it('AC-34.17 offers Reload when someone else changed the company meanwhile (409 tenant_stale)', async () => {
    servePlatform({ writes: { [`POST ${invitePath}`]: refusal(409, 'tenant_stale') } })
    renderApp('/platform/t-harbour')
    const dialog = await replacementDialog()

    fillAndSend(dialog)

    expect(await screen.findByText('This company was changed by someone else')).toBeTruthy()
    await dialogClosed()
  })

  it('AC-34.17 offers no replacement on a suspended company', async () => {
    servePlatform({ companies: [company('t-summit', 'Summit Staffing', { status: 'Suspended' })] })
    renderApp('/platform/t-summit')
    await screen.findByRole('heading', { name: 'Owner' })

    expect(screen.queryByRole('button', { name: 'Invite a replacement owner' })).toBeNull()
  })

  it('AC-34.18 lists a pending replacement with its address and expiry beside the owners, and resends it', async () => {
    const api = servePlatform({ companies: [{ ...harbour, owner: replacement({ expired: true }) }] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Owner' })

    expect(ownerCard().getByText('dana.lee@example.com')).toBeTruthy()
    expect(ownerCard().getByText('Expired').getAttribute('data-tone')).toBe('danger')
    fireEvent.click(ownerCard().getByRole('button', { name: 'Resend' }))

    expect(await screen.findByText('Invitation resent')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: `${invitePath}/resend`, body: undefined }])
    expect(await ownerCard().findByText(/expires 30 Dec 2026/)).toBeTruthy()
  })

  it('AC-34.18 revokes a pending replacement after a confirmation; the owners stay', async () => {
    const api = servePlatform({ companies: [{ ...harbour, owner: replacement() }] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Owner' })

    expect(ownerCard().getByText(/Replacement owner · Invitation expires 30 Dec 2026/)).toBeTruthy()
    fireEvent.click(ownerCard().getByRole('button', { name: 'Revoke' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Revoke invitation' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Revoke invitation' }))

    expect(await screen.findByText('Invitation revoked')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'DELETE', path: invitePath, body: undefined }])
    expect(await ownerCard().findByRole('button', { name: 'Invite a replacement owner' })).toBeTruthy()
    expect(ownerCard().queryByText('dana.lee@example.com')).toBeNull()
    expect(ownerCard().getByText('This company has an owner. Its owners invite and manage members.')).toBeTruthy()
  })

  it('AC-34.8 still shows the first-owner form, not the replacement, for a company without an owner', async () => {
    servePlatform({ companies: [company('t-harbour', 'Harbour Crew', { owner: owners.none })] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Owner' })

    expect(ownerCard().getByLabelText('Owner email')).toBeTruthy()
    expect(ownerCard().queryByRole('button', { name: 'Invite a replacement owner' })).toBeNull()
  })
})
