import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { alex, jo, me, openDialog, priya, roles, rowOf, sam, serveMembers } from '@/test/members'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const payroll = { id: 'r-payroll', name: 'Payroll', assignable: true, limitable: true, siteLimitPermissions: [] }

describe('custom roles on the Members page', () => {
  it('AC-35.22 offers no action on a member the server calls not changeable, and says why', async () => {
    serveMembers({ members: [me, sam, { ...priya, changeable: false }, jo] })
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(rowOf(priya.email).getByText('Has permissions you do not hold')).toBeTruthy()
    expect(rowOf(priya.email).queryByRole('button')).toBeNull()
    expect(rowOf(jo.email).getByRole('button', { name: `Remove ${jo.email}` })).toBeTruthy()
  })

  it('AC-35.11 words a locked invitation by its role: not "Owner only" for another one', async () => {
    serveMembers({ roles: roles.map((role) => (role.id === 'r-admin' ? { ...role, assignable: false } : role)) })
    renderApp('/app/members')

    await screen.findByText(alex.email)
    expect(rowOf(alex.email).getByText('Has permissions you do not hold')).toBeTruthy()
    expect(rowOf(alex.email).queryByRole('button')).toBeNull()
  })

  it.each([
    [['r-owner'], 'Only an owner can give the Owner role.'],
    [['r-owner', 'r-payroll'], 'You can only give roles whose permissions you hold. Only an owner can give the Owner role.'],
  ])('AC-35.11 explains under the role select why %j cannot be given', async (locked, hint) => {
    signInAs('Admin')
    serveMembers({
      members: [{ ...me, roleId: 'r-admin', roleName: 'Admin', isOwner: false }, sam, jo],
      roles: [...roles, payroll].map((role) => ({ ...role, assignable: !locked.includes(role.id) })),
    })
    renderApp('/app/members')

    const invite = await openDialog('Invite member', 'Invite member')
    expect(invite.getByText(hint)).toBeTruthy()
  })

  it('AC-35.2 AC-35.11 offers a custom role when inviting and when changing a role', async () => {
    serveMembers({ roles: [...roles, payroll] })
    renderApp('/app/members')

    const invite = await openDialog('Invite member', 'Invite member')
    expect(invite.getByRole('option', { name: 'Payroll' })).toBeTruthy()
    fireEvent.click(invite.getByRole('button', { name: 'Cancel' }))

    const change = await openDialog(`Change role of ${jo.email}`, 'Change role')
    expect(change.getByRole('option', { name: 'Payroll' })).toBeTruthy()
  })
})
