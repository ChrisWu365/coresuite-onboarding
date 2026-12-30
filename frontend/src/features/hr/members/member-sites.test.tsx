import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { alex, dialogClosed, jo, me, openDialog, priya, problem, rowOf, serveMembers } from '@/test/members'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const limitedJo = { ...jo, siteLimited: true, siteIds: ['s-harbour', 's-mill'] }
const open = () => openDialog(`Limit sites of ${jo.email}`, `What ${jo.email} sees`)
const save = (dialog: Awaited<ReturnType<typeof open>>) => fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

describe('AC-55.1 the Members page shows who is limited', () => {
  it('AC-55.1 AC-55.19 names the sites of members and invitations, inactive ones marked', async () => {
    signInAs('Member', ['members.read'])
    serveMembers({ members: [me, limitedJo, priya], invitations: [{ ...alex, siteLimited: true, siteIds: [] }] })
    renderApp('/app/members')

    await screen.findByText(jo.email)
    expect(rowOf(jo.email).getByText('Limited')).toBeTruthy()
    expect(rowOf(jo.email).getByText('Harbour Yard, Old Mill (inactive)')).toBeTruthy()
    expect(rowOf(priya.email).getByText('All sites')).toBeTruthy()
    expect(rowOf(alex.email).getByText('No sites: sees nobody')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^Limit sites of/ })).toBeNull()
  })

  it('AC-55.3 AC-55.4 offers no limit on a row that is not limitable', async () => {
    serveMembers()
    renderApp('/app/members')

    expect(await screen.findByRole('button', { name: `Limit sites of ${jo.email}` })).toBeTruthy()
    expect(screen.queryByRole('button', { name: `Limit sites of ${me.email}` })).toBeNull()
  })
})

describe('AC-55.1 the dialog "Limit to sites"', () => {
  it('AC-55.1 AC-55.7 saves the chosen sites and says what the role keeps', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await open()

    fireEvent.click(dialog.getByRole('radio', { name: 'Only people at these sites' }))
    expect(dialog.getByText('see employees, see sites and see H&S documents')).toBeTruthy()
    expect(dialog.getByText(/Everything else in the role is switched off/)).toBeTruthy()
    expect(dialog.getByRole('checkbox', { name: 'Old Mill Inactive' })).toBeTruthy()
    fireEvent.click(dialog.getByRole('checkbox', { name: 'North Depot' }))
    save(dialog)

    await dialogClosed()
    expect(api.writes()).toEqual([{ method: 'PUT', path: '/api/admin/members/u-jo/sites', body: { siteLimited: true, siteIds: ['s-north'] } }])
    expect(await screen.findByText('Saved')).toBeTruthy()
  })

  it('AC-55.5 warns that without a site the member sees nobody, and still saves', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await open()

    fireEvent.click(dialog.getByRole('radio', { name: 'Only people at these sites' }))
    expect(dialog.getByText('This member will see nobody until you choose a site.')).toBeTruthy()
    save(dialog)

    await waitFor(() => expect(api.writes()[0]?.body).toEqual({ siteLimited: true, siteIds: [] }))
  })

  it('AC-55.1 removes a limit without sending the old sites', async () => {
    const api = serveMembers({ members: [me, limitedJo] })
    renderApp('/app/members')
    const dialog = await open()

    expect(dialog.getByRole<HTMLInputElement>('checkbox', { name: 'Harbour Yard' }).checked).toBe(true)
    fireEvent.click(dialog.getByRole('radio', { name: 'People at all sites, and people without a site' }))
    save(dialog)

    await waitFor(() => expect(api.writes()[0]?.body).toEqual({ siteLimited: false, siteIds: [] }))
  })

  it.each([
    [409, 'status', 'An owner cannot be limited to sites.'],
    [400, 'siteIds', 'A site was not found.'],
  ])('AC-55.1 AC-55.3 shows the %i of the server in the dialog', async (status, field, message) => {
    serveMembers({}, { 'PUT /api/admin/members/u-jo/sites': problem(status, { [field]: [message] }) })
    renderApp('/app/members')
    const dialog = await open()

    fireEvent.click(dialog.getByRole('radio', { name: 'Only people at these sites' }))
    save(dialog)

    expect((await dialog.findByRole('alert')).textContent).toContain(message)
  })
})

describe('AC-55.2 inviting with a limit', () => {
  async function invite(role: string) {
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(dialog.getByLabelText('Email'), { target: { value: 'dana@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: role } })
    return dialog
  }
  const send = (dialog: Awaited<ReturnType<typeof invite>>) => fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

  it('AC-55.2 sends the chosen sites', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await invite('r-admin')

    fireEvent.click(dialog.getByRole('radio', { name: 'Only people at these sites' }))
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Harbour Yard' }))
    send(dialog)

    await dialogClosed()
    expect(api.writes()[0]?.body).toEqual({ email: 'dana@example.com', roleId: 'r-admin', siteLimited: true, siteIds: ['s-harbour'] })
  })

  it('AC-55.3 an Owner hides the choice and gets no limit, also after one was chosen', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await invite('r-admin')

    fireEvent.click(dialog.getByRole('radio', { name: 'Only people at these sites' }))
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Harbour Yard' }))
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-owner' } })
    expect(dialog.getByText('An owner always sees everyone.')).toBeTruthy()
    expect(dialog.queryByRole('radio')).toBeNull()
    send(dialog)

    await dialogClosed()
    expect(api.writes()[0]?.body).toEqual({ email: 'dana@example.com', roleId: 'r-owner', siteLimited: false, siteIds: [] })
  })
})

describe('AC-55.3 changing the role of a limited member', () => {
  it('AC-55.3 says that a limit exists', async () => {
    serveMembers({ members: [me, limitedJo] })
    renderApp('/app/members')
    const dialog = await openDialog(`Change role of ${jo.email}`, 'Change role')

    expect(dialog.getByText(/limited to these sites: Harbour Yard, Old Mill \(inactive\)/)).toBeTruthy()
    expect(within(dialog.getByRole('combobox')).getByRole('option', { name: 'Owner' })).toBeTruthy()
  })
})
