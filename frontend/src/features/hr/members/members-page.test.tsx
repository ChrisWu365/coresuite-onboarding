import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { alex, jo, me, mia, priya, ravi, rowOf, sam, serveMembers } from '@/test/members'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('members page', () => {
  it('AC-33.15 lists the members with email, role and the NZ day they joined, and marks the caller', async () => {
    serveMembers()
    renderApp('/app/members')

    await screen.findByText(jo.email)
    const row = rowOf(sam.email)
    expect(screen.getAllByRole('columnheader').slice(0, 5).map((cell) => cell.textContent)).toEqual(['Email', 'Role', 'Sees', 'Member since', 'Actions'])
    expect(row.getByText('Owner')).toBeTruthy()
    expect(row.getByText('3 Mar 2026')).toBeTruthy()
    expect(rowOf(priya.email).getByText('12 May 2026')).toBeTruthy()
    expect(rowOf(me.email).getByText('You')).toBeTruthy()
    expect(rowOf(sam.email).queryByText('You')).toBeNull()
    expect(screen.getByText('4 members')).toBeTruthy()
  })

  it('AC-33.15 lists the open invitations with who invited, the expiry day, and "Expired" through the status badge', async () => {
    serveMembers()
    renderApp('/app/members')

    await screen.findByText(mia.email)
    const expired = rowOf(mia.email)
    expect(screen.getAllByRole('columnheader').map((cell) => cell.textContent)).toContain('Invited by')
    expect(expired.getByText('Expired').getAttribute('data-tone')).toBe('danger')
    expect(expired.getByText(me.email)).toBeTruthy()
    expect(rowOf(alex.email).getByText('23 Dec 2026')).toBeTruthy()
    expect(rowOf(alex.email).queryByText('Expired')).toBeNull()
    expect(rowOf(ravi.email).getByText(sam.email)).toBeTruthy()
  })

  it('AC-33.17 marks the only owner as the last owner and offers no action on their own row', async () => {
    serveMembers({ members: [me, { ...sam, roleId: 'r-admin', roleName: 'Admin', isOwner: false }, priya, jo] })
    renderApp('/app/members')

    await screen.findByText('Last owner')
    const own = rowOf(me.email)
    expect(own.getByText('Last owner').getAttribute('data-tone')).toBe('warning')
    expect(own.queryByRole('button')).toBeNull()
    expect(rowOf(priya.email).getByRole('button', { name: `Remove ${priya.email}` })).toBeTruthy()
  })

  it('AC-33.17 offers the actions on the own row while there is another owner, with no "Last owner" mark', async () => {
    serveMembers()
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(screen.queryByText('Last owner')).toBeNull()
    expect(rowOf(me.email).getByRole('button', { name: `Remove ${me.email}` })).toBeTruthy()
  })

  it('AC-33.4 locks the Owner rows and invitations for an Admin: "Owner only", no actions, and no Owner role to give', async () => {
    signInAs('Admin')
    serveMembers({
      members: [{ ...me, roleId: 'r-admin', roleName: 'Admin', isOwner: false }, { ...sam, changeable: false }, priya, jo],
      roles: [
        { id: 'r-owner', name: 'Owner', assignable: false, limitable: false, siteLimitPermissions: [] },
        { id: 'r-admin', name: 'Admin', assignable: true, limitable: true, siteLimitPermissions: [] },
        { id: 'r-member', name: 'Member', assignable: true, limitable: true, siteLimitPermissions: [] },
      ],
    })
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(rowOf(sam.email).getByText('Owner only')).toBeTruthy()
    expect(rowOf(sam.email).queryByRole('button')).toBeNull()
    expect(rowOf(ravi.email).getByText('Owner only')).toBeTruthy()
    expect(rowOf(ravi.email).queryByRole('button')).toBeNull()
    expect(rowOf(jo.email).getByRole('button', { name: `Change role of ${jo.email}` })).toBeTruthy()
    expect(rowOf(alex.email).getByRole('button', { name: `Resend invitation to ${alex.email}` })).toBeTruthy()

    fireEvent.click(rowOf(jo.email).getByRole('button', { name: `Change role of ${jo.email}` }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Change role' }))
    expect(dialog.getAllByRole('option').map((option) => option.textContent)).toEqual(['Choose a role', 'Admin', 'Member'])
    expect(dialog.getByText('Only an owner can give the Owner role.')).toBeTruthy()
  })

  it('AC-33.15 shows a message and no table while loading', async () => {
    mockUnansweredApi()
    renderApp('/app/members')

    expect(await screen.findByText('Loading members…')).toBeTruthy()
    expect(screen.queryByRole('table')).toBeNull()
  })

  it('AC-33.15 shows the error with a Retry that loads the page', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp('/app/members')

    expect(await screen.findByText('Could not load the members.')).toBeTruthy()
    serveMembers()
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText(jo.email)).toBeTruthy()
    expect(screen.queryByText('Could not load the members.')).toBeNull()
  })

  it('AC-33.15 says there are no open invitations, and still lists the members', async () => {
    serveMembers({ invitations: [] })
    renderApp('/app/members')

    expect(await screen.findByText('No open invitations')).toBeTruthy()
    expect(screen.getByText('People you invite appear here until they accept.')).toBeTruthy()
    expect(screen.getByText(jo.email)).toBeTruthy()
  })

  it('AC-31.15 gives a read-only role no buttons and no actions column', async () => {
    signInAs('Member', ['members.read'])
    serveMembers()
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(screen.queryByRole('button', { name: 'Invite member' })).toBeNull()
    expect(screen.queryByRole('button', { name: /Remove|Change role|Resend|Revoke/ })).toBeNull()
    expect(screen.queryByText('Owner only')).toBeNull()
  })

  it('AC-31.15 lets a role with members.invite but not members.manage act on invitations only', async () => {
    signInAs('Member', ['members.read', 'members.invite'])
    serveMembers()
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(screen.getByRole('button', { name: 'Invite member' })).toBeTruthy()
    expect(screen.getByRole('button', { name: `Revoke invitation for ${alex.email}` })).toBeTruthy()
    expect(screen.queryByRole('button', { name: `Remove ${jo.email}` })).toBeNull()
  })

  it('AC-31.15 shows a Member the page without access and requests nothing', async () => {
    signInAs('Member')
    const api = serveMembers()
    renderApp('/app/members')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(api.calls).toEqual([])
  })

  it('AC-33.21 shows the permission message when the server refuses the list, and asks `me` again', async () => {
    mockApi(() => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }))
    renderApp('/app/members')

    expect(await screen.findByText('Could not load the members.')).toBeTruthy()
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter((call) => new URL((call[0] as Request).url).pathname === '/api/admin/me').length).toBeGreaterThan(1))
  })
})
