import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { alex, dialogClosed, forbidden, jo, me, mia, priya, problem, ravi, rowOf, sam, serveMembers } from '@/test/members'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const countOf = (calls: { method: string; path: string }[], method: string, path: string) => calls.filter((call) => call.method === method && call.path === path).length

describe('change role and remove', () => {
  it('AC-33.16 changes the role of a member and says it applies to their next request', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(jo.email).getByRole('button', { name: `Change role of ${jo.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Change role' }))

    expect(dialog.getByLabelText<HTMLSelectElement>('Role').value).toBe('r-member')
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-admin' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await dialogClosed()
    expect(await screen.findByText('Role changed')).toBeTruthy()
    expect(screen.getByText('It applies to their next request.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'PUT', path: `/api/admin/members/${jo.userId}/role`, body: { roleId: 'r-admin' } }])
  })

  it('AC-33.17 shows a 409 last_owner of a role change as an alert in the dialog', async () => {
    const message = 'A company must keep at least one Owner.'
    serveMembers({}, { [`PUT /api/admin/members/${sam.userId}/role`]: problem(409, { status: [message] }) })
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(sam.email).getByRole('button', { name: `Change role of ${sam.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Change role' }))
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    expect(screen.queryByText('Role changed')).toBeNull()
  })

  it('AC-33.16 asks `me` again after the caller changed their own role', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    await screen.findByText(jo.email)
    const meCalls = () => vi.mocked(fetch).mock.calls.filter((call) => new URL((call[0] as Request).url).pathname === '/api/admin/me').length
    const before = meCalls()
    fireEvent.click(rowOf(me.email).getByRole('button', { name: `Change role of ${me.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Change role' }))
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-admin' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(meCalls()).toBeGreaterThan(before))
    expect(api.writes()).toHaveLength(1)
  })

  it('AC-33.16 removes a member after a danger confirmation naming them and the company', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(jo.email).getByRole('button', { name: `Remove ${jo.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Remove member' }))

    expect(dialog.getByText(`Remove ${jo.email} from Acme Ltd? They can no longer open this company. Their account and other companies are unchanged.`)).toBeTruthy()
    expect(dialog.getByRole('button', { name: 'Remove member' }).getAttribute('data-variant')).toBe('danger')
    fireEvent.click(dialog.getByRole('button', { name: 'Remove member' }))

    await dialogClosed()
    expect(await screen.findByText('Member removed')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'DELETE', path: `/api/admin/members/${jo.userId}`, body: undefined }])
  })

  it('AC-33.17 shows a 409 last_owner of a removal as an alert in the dialog', async () => {
    const message = 'A company must keep at least one Owner.'
    serveMembers({}, { [`DELETE /api/admin/members/${sam.userId}`]: problem(409, { status: [message] }) })
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(sam.email).getByRole('button', { name: `Remove ${sam.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Remove member' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Remove member' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
  })

  it('AC-33.4 shows a refusal of the server as the permission message and keeps the dialog', async () => {
    signInAs('Admin')
    serveMembers({ members: [{ ...me, roleId: 'r-admin', roleName: 'Admin', isOwner: false }, priya, jo] }, { [`DELETE /api/admin/members/${jo.userId}`]: forbidden('permission_denied') })
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(jo.email).getByRole('button', { name: `Remove ${jo.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Remove member' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Remove member' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('You do not have permission to do this.')
  })
})

describe('resend and revoke', () => {
  it('AC-33.5 resends after a confirmation that says the earlier link stops working', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(mia.email).getByRole('button', { name: `Resend invitation to ${mia.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Resend invitation' }))

    expect(dialog.getByText(/The earlier link stops working\./)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Resend invitation' }))

    await dialogClosed()
    expect(await screen.findByText('Invitation resent')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: `/api/admin/members/invitations/${mia.id}/resend`, body: undefined }])
  })

  it('AC-33.5 shows the 502 of a resend in the dialog: the earlier link keeps working', async () => {
    const detail = 'The invitation email could not be sent. Try again later.'
    serveMembers({}, { [`POST /api/admin/members/invitations/${alex.id}/resend`]: { status: 502, body: { status: 502, detail } } })
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(alex.email).getByRole('button', { name: `Resend invitation to ${alex.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Resend invitation' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Resend invitation' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(detail)
  })

  it('AC-33.6 revokes after a danger confirmation', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(alex.email).getByRole('button', { name: `Revoke invitation for ${alex.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Revoke invitation' }))

    expect(dialog.getByText(`Revoke the invitation for ${alex.email}? The link in their email stops working.`)).toBeTruthy()
    expect(dialog.getByRole('button', { name: 'Revoke invitation' }).getAttribute('data-variant')).toBe('danger')
    fireEvent.click(dialog.getByRole('button', { name: 'Revoke invitation' }))

    await dialogClosed()
    expect(await screen.findByText('Invitation revoked')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: `/api/admin/members/invitations/${alex.id}/revoke`, body: undefined }])
  })

  it.each([
    ['resend', 'Resend invitation', `Resend invitation to ${alex.email}`, `/api/admin/members/invitations/${alex.id}/resend`],
    ['revoke', 'Revoke invitation', `Revoke invitation for ${alex.email}`, `/api/admin/members/invitations/${alex.id}/revoke`],
  ])('AC-33.6 closes the %s dialog on a 409, refreshes, and keeps the message on the page', async (_name, dialogName, button, path) => {
    const api = serveMembers({}, { [`POST ${path}`]: problem(409, { status: ['That invitation can no longer be changed.'] }) })
    renderApp('/app/members')
    await screen.findByText(jo.email)
    fireEvent.click(rowOf(alex.email).getByRole('button', { name: button }))
    const dialog = within(await screen.findByRole('dialog', { name: dialogName }))
    fireEvent.click(dialog.getByRole('button', { name: dialogName }))

    await dialogClosed()
    const alert = screen.getByText('That invitation changed while you were working').closest('[role="alert"]')!
    expect(alert.textContent).toContain('The lists below show the current state.')
    await waitFor(() => expect(countOf(api.calls, 'GET', '/api/admin/members')).toBe(2))
    expect(screen.queryByText('Invitation resent')).toBeNull()
  })

  it('AC-33.6 does not offer Owner invitations to an Admin, so they cannot be resent or revoked from the page', async () => {
    signInAs('Admin')
    serveMembers({
      members: [{ ...me, roleId: 'r-admin', roleName: 'Admin', isOwner: false }, sam, jo],
      roles: [{ id: 'r-owner', name: 'Owner', assignable: false, limitable: false, siteLimitPermissions: [] }, { id: 'r-admin', name: 'Admin', assignable: true, limitable: true, siteLimitPermissions: [] }, { id: 'r-member', name: 'Member', assignable: true, limitable: true, siteLimitPermissions: [] }],
    })
    renderApp('/app/members')
    await screen.findByText(jo.email)

    expect(within(screen.getAllByRole('table')[1]!).getAllByRole('button', { name: /^(Resend|Revoke)/ })).toHaveLength(4)
    expect(rowOf(ravi.email).queryByRole('button')).toBeNull()
  })
})
