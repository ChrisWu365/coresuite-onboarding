import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { auditor, box, infos, openSheet, owner, payroll, serveRoles } from '@/test/custom-roles'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const row = (name: string) => within(screen.getByRole('row', { name: new RegExp(`^${name}`) }))

describe('roles page', () => {
  it('AC-35.1 lists custom and system roles with their permissions and use; a system role can only be viewed', async () => {
    serveRoles()
    renderApp('/app/roles')

    await screen.findByText('Payroll')
    expect(screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)).toEqual(['Custom roles', 'System roles'])
    expect(row('Payroll').getByText('2 of 10 permissions')).toBeTruthy()
    expect(row('Payroll').getByText('2 members, 1 invited')).toBeTruthy()
    expect(row('Auditor').getByText('Not in use')).toBeTruthy()
    expect(row('Owner').getByText('Everything')).toBeTruthy()
    expect(row('Owner').getAllByRole('button').map((button) => button.textContent)).toEqual(['View'])
    expect(screen.getByText('Every company has these. They cannot be changed.')).toBeTruthy()
  })

  it('AC-35.1 shows a system role read only, with only what it holds', async () => {
    serveRoles(() => ({ roles: [{ ...owner, permissions: ['employees.read'] }] }))
    renderApp('/app/roles')

    const sheet = await openSheet('View Owner', 'Owner')
    expect(sheet.getByText('A system role. It cannot be changed.')).toBeTruthy()
    expect(sheet.getAllByRole('checkbox')).toHaveLength(1)
    expect(box(sheet, 'See employees').checked && box(sheet, 'See employees').disabled).toBe(true)
    expect(sheet.queryByRole('textbox')).toBeNull()
    fireEvent.click(sheet.getAllByRole('button', { name: 'Close' })[0]!)
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-35.19 offers only View, with the reason, on a custom role with permissions the caller lacks', async () => {
    serveRoles(() => ({ roles: [owner, { ...payroll, editable: false }], permissions: infos(['pay.read']) }))
    renderApp('/app/roles')

    await screen.findByText('Payroll')
    expect(row('Payroll').getByText('Has permissions you do not hold')).toBeTruthy()
    expect(row('Payroll').queryByRole('button', { name: /Edit|Delete/ })).toBeNull()
    const sheet = await openSheet('View Payroll', 'Payroll')
    expect(sheet.getByText('You cannot change this role, because it holds permissions that you do not hold.')).toBeTruthy()
    expect(sheet.queryByText('You do not hold this permission')).toBeNull()
  })

  it('AC-35.1 says there are no custom roles yet, and still lists the system roles', async () => {
    serveRoles(() => ({ roles: [owner] }))
    renderApp('/app/roles')

    expect(await screen.findByText('No custom roles yet')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'View Owner' })).toBeTruthy()
  })

  it('AC-35.1 shows a message and no table while loading', async () => {
    mockUnansweredApi()
    renderApp('/app/roles')

    expect(await screen.findByText('Loading roles…')).toBeTruthy()
    expect(screen.queryByRole('table')).toBeNull()
    expect(screen.queryByRole('button', { name: 'New role' })).toBeNull()
  })

  it('AC-35.1 shows the error with a Retry that loads the page', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp('/app/roles')

    expect(await screen.findByText('Could not load the roles.')).toBeTruthy()
    serveRoles(() => ({ roles: [owner, auditor] }))
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('Auditor')).toBeTruthy()
  })

  it('AC-35.14 shows an Admin the page without access and requests nothing', async () => {
    signInAs('Admin')
    const api = serveRoles()
    renderApp('/app/roles')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(api.calls.filter((call) => call.path.startsWith('/api/admin/roles'))).toEqual([])
  })
})
