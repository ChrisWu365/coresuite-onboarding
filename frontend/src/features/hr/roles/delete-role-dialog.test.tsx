import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { openSheet, serveRoles } from '@/test/custom-roles'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const open = (name: string) => openSheet(`Delete ${name}`, 'Delete role')
const confirm = (dialog: Awaited<ReturnType<typeof open>>) => fireEvent.click(dialog.getByRole('button', { name: 'Delete role' }))
const deletePath = 'DELETE /api/admin/roles/r-auditor'

describe('delete role', () => {
  it('AC-35.9 deletes an unused role and says the history keeps its name', async () => {
    const api = serveRoles()
    renderApp('/app/roles')
    const dialog = await open('Auditor')
    expect(dialog.getByText('Delete Auditor? Nobody has this role. The history keeps its name.')).toBeTruthy()

    confirm(dialog)

    expect(await screen.findByText('Role deleted')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'DELETE', path: '/api/admin/roles/r-auditor', body: undefined }])
  })

  it('AC-35.9 shows both numbers for a role in use, with no way to delete it', async () => {
    serveRoles()
    renderApp('/app/roles')
    const dialog = await open('Payroll')

    expect(dialog.getByText('Payroll is in use')).toBeTruthy()
    expect(dialog.getByRole('alert').textContent).toContain('2 members have this role and 1 invitation offers it.')
    expect(dialog.queryByRole('button', { name: 'Delete role' })).toBeNull()
  })

  it('AC-35.9 AC-35.10 shows the server numbers when the list was stale', async () => {
    serveRoles(undefined, {
      [deletePath]: {
        status: 409,
        body: { title: 'Conflict', status: 409, errors: { status: ['This role is in use.'] }, reason: 'role_in_use', memberCount: 1, pendingInvitationCount: 0 },
      },
    })
    renderApp('/app/roles')
    const dialog = await open('Auditor')

    confirm(dialog)

    const text = await within(document.body).findByText(/1 member has this role and 0 invitations offer it\./)
    expect(text).toBeTruthy()
    expect(screen.getByText('Auditor is in use')).toBeTruthy()
  })

  it('AC-35.19 keeps the dialog with the permission message on 403', async () => {
    serveRoles(undefined, { [deletePath]: { status: 403, body: { title: 'Forbidden', status: 403, reason: 'permission_denied' } } })
    renderApp('/app/roles')
    const dialog = await open('Auditor')

    confirm(dialog)

    expect(await dialog.findByText('You do not have permission to do this.')).toBeTruthy()
  })

  it('AC-35.14 closes and says so when the role was already deleted', async () => {
    serveRoles(undefined, { [deletePath]: { status: 404, body: { title: 'Not found', status: 404 } } })
    renderApp('/app/roles')
    confirm(await open('Auditor'))

    expect(await screen.findByText('That role was deleted meanwhile')).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})
