import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createMemoryHistory, createRouter } from '@tanstack/react-router'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { routerDefaults } from '@/components/layout/router-defaults'
import { routeTree } from '@/routeTree.gen'
import { box, infos, openSheet, owner, payroll, serveRoles, type, type Sheet } from '@/test/custom-roles'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const create = () => openSheet('New role', 'New role')
const edit = () => openSheet('Edit Payroll', 'Edit role')
const save = (sheet: Sheet, name = 'Create role') => fireEvent.click(sheet.getByRole('button', { name }))
const problem = (status: number, errors: Record<string, string[]>, extra: object = {}) => ({ status, body: { title: 'Request failed', status, errors, ...extra } })

/** As `renderApp`, but nothing goes stale by itself: a list is asked for again only when something invalidates it. */
function renderFreshApp(path: string) {
  const router = createRouter({ routeTree, history: createMemoryHistory({ initialEntries: [path] }), ...routerDefaults })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } })}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

describe('role sheet', () => {
  it('AC-35.4 AC-35.16 ticks and locks included permissions with the one that brings them, through a chain', async () => {
    serveRoles()
    renderApp('/app/roles')
    const sheet = await create()

    fireEvent.click(box(sheet, 'Manage H&S documents'))
    expect(box(sheet, 'See H&S documents').checked).toBe(true)
    expect(box(sheet, 'See H&S documents').disabled).toBe(true)
    expect(box(sheet, 'See employees').checked).toBe(true)
    expect(sheet.getByText('Included by Manage H&S documents')).toBeTruthy()
    expect(sheet.getByText('Included by See H&S documents')).toBeTruthy()
    expect(box(sheet, 'See pay rates').checked).toBe(false)

    fireEvent.click(box(sheet, 'Manage H&S documents'))
    expect(box(sheet, 'See employees').checked).toBe(false)
    expect(sheet.getByRole('group', { name: 'Health and safety' })).toBeTruthy()
  })

  it('AC-35.17 says what is still needed without ticking it, and does not save', async () => {
    const api = serveRoles()
    renderApp('/app/roles')
    const sheet = await create()
    type(sheet, 'Recruiter')

    fireEvent.click(box(sheet, 'Manage candidates'))
    expect(sheet.getByRole('alert').textContent).toBe(
      'Also tick: See personal details, See health answers, See pay rates. The link sent to a candidate opens all of them.',
    )
    expect(box(sheet, 'See pay rates').checked).toBe(false)
    save(sheet)
    await waitFor(() => expect(document.activeElement).toBe(box(sheet, 'Manage candidates')))
    expect(api.writes()).toEqual([])
  })

  it('AC-35.5 disables the permissions the caller lacks and says why', async () => {
    serveRoles(() => ({ permissions: infos(['pay.read']) }))
    renderApp('/app/roles')
    const sheet = await create()

    expect(box(sheet, 'See pay rates').disabled).toBe(true)
    expect(sheet.getByText('You do not hold this permission')).toBeTruthy()
    expect(box(sheet, 'See health answers').disabled).toBe(false)
  })

  it('AC-35.3 asks for a name and a permission before calling the server', async () => {
    const api = serveRoles()
    renderApp('/app/roles')
    const sheet = await create()

    save(sheet)
    expect(await sheet.findByText('Enter a name.')).toBeTruthy()
    expect(sheet.getByText('Tick at least one permission.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it('AC-35.2 sends the name and the permissions with the included ones, then says the role can be chosen', async () => {
    const api = serveRoles()
    renderApp('/app/roles')
    const sheet = await create()

    type(sheet, '  Inductor ')
    fireEvent.click(box(sheet, 'See H&S documents'))
    save(sheet)

    expect(await screen.findByText('You can choose it on the Members page now.')).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/admin/roles', body: { name: 'Inductor', permissions: ['hs.read', 'employees.read'] } }])
  })

  it.each([
    ['name', 'Another role already has this name.', 409],
    ['permissions', 'A chosen permission needs other permissions in the same role.', 400],
  ])('AC-35.3 AC-35.23 shows the server message for %s in the sheet', async (field, message, status) => {
    serveRoles(undefined, { 'POST /api/admin/roles': problem(status, { [field]: [message] }) })
    renderApp('/app/roles')
    const sheet = await create()

    type(sheet, 'payroll')
    fireEvent.click(box(sheet, 'See employees'))
    save(sheet)

    expect((await sheet.findByRole('alert')).textContent).toBe(message)
    expect(sheet.getByLabelText('Name').getAttribute('aria-invalid')).toBe(String(field === 'name'))
  })

  it('AC-35.6 edits with the version it read, and asks for `me`, the roles and the members again', async () => {
    const api = serveRoles(undefined, { 'GET /api/admin/members': { status: 200, body: { members: [], invitations: [], roles: [] } } })
    const router = renderFreshApp('/app/members')
    const loads = (path: string) => api.calls.filter((call) => call.method === 'GET' && call.path === path).length
    // `me` is answered by the fake server before it records a call, so it is counted on `fetch`.
    const meLoads = () => vi.mocked(fetch).mock.calls.filter(([input]) => new URL((input as Request).url).pathname === '/api/admin/me').length
    await screen.findByRole('button', { name: 'Invite member' })
    await act(() => router.navigate({ to: '/app/roles' }))
    const sheet = await edit()
    const meBefore = meLoads()

    fireEvent.click(box(sheet, 'See health answers'))
    save(sheet, 'Save changes')

    expect(await screen.findByText('It applies to the next request of its members.')).toBeTruthy()
    expect(api.writes()[0]).toEqual({
      method: 'PUT',
      path: '/api/admin/roles/r-payroll',
      body: { name: 'Payroll', permissions: ['employees.read', 'health.read', 'pay.read'], version: 7 },
    })
    expect(loads('/api/admin/roles')).toBe(2)
    await waitFor(() => expect(meLoads()).toBe(meBefore + 1))
    expect(loads('/api/admin/members')).toBe(1)
    await act(() => router.navigate({ to: '/app/members' }))
    await waitFor(() => expect(loads('/api/admin/members')).toBe(2))
  })

  it('AC-35.7 shows the stale alert; Reload opens the current version', async () => {
    let current = payroll
    serveRoles(() => ({ roles: [owner, current] }), {
      'PUT /api/admin/roles/r-payroll': problem(409, { version: ['Someone else changed this role.'] }, { reason: 'role_stale' }),
    })
    renderApp('/app/roles')
    const sheet = await edit()

    type(sheet, 'Mine')
    current = { ...payroll, name: 'Payroll team', version: 8 }
    save(sheet, 'Save changes')
    expect(await sheet.findByText('Someone else changed this role')).toBeTruthy()
    fireEvent.click(sheet.getByRole('button', { name: 'Reload' }))

    await waitFor(() => expect(sheet.getByLabelText<HTMLInputElement>('Name').value).toBe('Payroll team'))
    expect(sheet.queryByText('Someone else changed this role')).toBeNull()
  })

  it('AC-35.5 AC-35.19 keeps the sheet open with the reason when the server refuses with 403', async () => {
    serveRoles(undefined, { 'PUT /api/admin/roles/r-payroll': { status: 403, body: { title: 'Forbidden', status: 403, reason: 'permission_denied' } } })
    renderApp('/app/roles')
    const sheet = await edit()

    type(sheet, 'Payroll 2')
    save(sheet, 'Save changes')

    expect(await sheet.findByText('You do not have permission to do this')).toBeTruthy()
    expect(sheet.getByText('The role holds a permission that you do not hold.')).toBeTruthy()
  })

  it('AC-35.14 closes the sheet and says so when the role was deleted meanwhile', async () => {
    serveRoles(undefined, { 'PUT /api/admin/roles/r-payroll': { status: 404, body: { title: 'Not found', status: 404 } } })
    renderApp('/app/roles')
    const sheet = await edit()

    type(sheet, 'Payroll 2')
    save(sheet, 'Save changes')

    expect(await screen.findByText('That role was deleted meanwhile')).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-35.7 shows any other refusal at the top of the sheet', async () => {
    serveRoles(undefined, { 'PUT /api/admin/roles/r-payroll': problem(409, { status: ['A system role cannot be changed or deleted.'] }, { reason: 'system_role' }) })
    renderApp('/app/roles')
    const sheet = await edit()

    type(sheet, 'Payroll 2')
    save(sheet, 'Save changes')

    expect(await sheet.findByText('A system role cannot be changed or deleted.')).toBeTruthy()
  })

  it('AC-35.2 asks before closing a changed form, and closes an unchanged one at once', async () => {
    serveRoles()
    renderApp('/app/roles')
    const sheet = await create()
    type(sheet, 'Draft')
    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Discard changes' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

    const again = await create()
    fireEvent.click(again.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(screen.queryByRole('alertdialog')).toBeNull()
  })
})
