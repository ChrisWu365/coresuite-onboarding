import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { dialogClosed, forbidden, openDialog, problem, serveMembers } from '@/test/members'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const email = () => screen.getByLabelText<HTMLInputElement>('Email')
const countOf = (calls: { method: string; path: string }[], method: string, path: string) => calls.filter((call) => call.method === method && call.path === path).length

describe('invite dialog', () => {
  it('AC-33.1 sends the email and role, closes, says it was sent, and shows no link anywhere (AC-33.7)', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')

    expect(dialog.getByText('They get an email with a link that works for 7 days. The link is never shown here.')).toBeTruthy()
    fireEvent.change(email(), { target: { value: ' dana.lee@example.com ' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-admin' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    await dialogClosed()
    expect(await screen.findByText('Invitation sent')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/admin/members/invitations', body: { email: 'dana.lee@example.com', roleId: 'r-admin', siteLimited: false, siteIds: [] } }])
    expect(countOf(api.calls, 'GET', '/api/admin/members')).toBe(2)
    expect(screen.queryByText(/copy/i)).toBeNull()
    expect(screen.queryByText(/https?:\/\//)).toBeNull()
  })

  it('AC-33.1 starts with no role chosen and offers every role the caller may give', async () => {
    serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')

    expect(dialog.getByLabelText<HTMLSelectElement>('Role').value).toBe('')
    expect(dialog.getAllByRole('option').map((option) => option.textContent)).toEqual(['Choose a role', 'Owner', 'Admin', 'Member'])
  })

  it('AC-33.1 asks for a valid email before sending anything', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')

    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))
    expect(await dialog.findByText('Enter an email address.')).toBeTruthy()
    fireEvent.change(email(), { target: { value: 'not-an-email' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    expect(await dialog.findByText('Enter a valid email address.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it('AC-33.1 asks for a role before sending anything', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'dana.lee@example.com' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    const shown = await dialog.findByText('Choose a role.')
    expect(shown.id).toBe('invite-role-error')
    expect(api.writes()).toEqual([])
  })

  it('AC-33.1 accepts an email of 256 characters and refuses one of 257', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.change(email(), { target: { value: `${'a'.repeat(244)}@example.com` } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))
    await dialogClosed()
    expect(api.writes()).toHaveLength(1)
  })

  it('AC-33.1 refuses an email of more than 256 characters', async () => {
    const api = serveMembers()
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.change(email(), { target: { value: `${'a'.repeat(245)}@example.com` } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    expect(await dialog.findByText('An email address has at most 256 characters.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it.each([
    ['an active member', 'This email address already belongs to a member of this company.'],
    ['an open invitation', 'This email address has an open invitation. Resend it instead.'],
  ])('AC-33.3 shows the 409 for %s under the email field and keeps the dialog open', async (_name, message) => {
    serveMembers({}, { 'POST /api/admin/members/invitations': problem(409, { email: [message] }) })
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'sam.rivera@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    const shown = await dialog.findByText(message)
    expect(shown.id).toBe('invite-email-error')
    expect(email().getAttribute('aria-invalid')).toBe('true')
    expect(screen.getAllByRole('alert').filter((alert) => alert.textContent === message)).toHaveLength(1)
    expect(dialog.getByRole('button', { name: 'Send invitation' })).toHaveProperty('disabled', false)
  })

  it('AC-33.2 shows the 502 detail in a danger alert at the top of the dialog and adds no invitation', async () => {
    const detail = 'The invitation email could not be sent. Try again later.'
    const api = serveMembers({}, { 'POST /api/admin/members/invitations': { status: 502, body: { title: 'Bad Gateway', status: 502, detail } } })
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'dana.lee@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    const alert = await dialog.findByRole('alert')
    expect(alert.textContent).toBe(detail)
    expect(alert.getAttribute('data-slot')).toBe('alert')
    expect(screen.queryByText('Invitation sent')).toBeNull()
    expect(countOf(api.calls, 'GET', '/api/admin/members')).toBe(1)
    expect(screen.queryByText('dana.lee@example.com')).toBeNull()
  })

  it('AC-33.4 shows a refused role as the permission message', async () => {
    serveMembers({}, { 'POST /api/admin/members/invitations': forbidden('permission_denied') })
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'dana.lee@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('You do not have permission to do this.')
  })

  it('AC-33.4 shows the 400 for a role of another company under the role field', async () => {
    serveMembers({}, { 'POST /api/admin/members/invitations': problem(400, { roleId: ["Choose one of this company's roles."] }) })
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'dana.lee@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    expect((await dialog.findByText("Choose one of this company's roles.")).id).toBe('invite-role-error')
  })

  it('AC-33.1 blocks Cancel and closing while the invitation is being sent', async () => {
    serveMembers({}, { 'POST /api/admin/members/invitations': { status: 200, body: {} } })
    let release = () => {}
    const { fetch: stub } = globalThis
    const inner = vi.mocked(stub).getMockImplementation()!
    vi.mocked(stub).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await new Promise<void>((resolve) => (release = resolve))
      return inner(input, init)
    })
    renderApp('/app/members')
    const dialog = await openDialog('Invite member', 'Invite member')
    fireEvent.change(email(), { target: { value: 'dana.lee@example.com' } })
    fireEvent.change(dialog.getByLabelText('Role'), { target: { value: 'r-member' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send invitation' }))

    const busy = await dialog.findByRole('button', { name: 'Sending the invitation…' })
    expect(busy).toHaveProperty('disabled', true)
    expect(dialog.getByRole('button', { name: 'Cancel' })).toHaveProperty('disabled', true)
    fireEvent.keyDown(dialog.getByRole('button', { name: 'Cancel' }), { key: 'Escape' })
    expect(screen.queryByRole('dialog', { name: 'Invite member' })).toBeTruthy()
    release()
    await dialogClosed()
  })
})
