import { focusManager } from '@tanstack/react-query'
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf } from '@/test/candidates'
import { employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  // Admin, not Owner: the "Who viewed" log is not part of these tests.
  signInAs('Admin')
})

const employee = employeeDetailOf()
const nextId = '99999999-9999-4999-8999-999999999999'
const ready = { candidateId: nextId, fullName: 'Tama Rewi', ready: 2, visaExpired: 1 }
const title = `${employee.fullName} is now an active employee`
const assignment = { id: 'a-1', siteId: 's-1', siteName: 'Depot', roleAtSite: null, startDate: '2099-01-01', endDate: null, isActive: true }

function serve(next: () => { status: number; body?: unknown }, assignments: unknown[] = []) {
  const paths: string[] = []
  let converted: string | null = null
  mockApi((method, url) => {
    paths.push(`${method} ${url.pathname}`)
    if (url.pathname === '/api/admin/candidates/next-to-activate') return next()
    if (method === 'POST' && url.pathname.endsWith('/activate')) {
      converted = employee.id
      return { status: 200, body: employee }
    }
    if (url.pathname === `/api/admin/candidates/${detailId}`) {
      return { status: 200, body: detailOf({ status: 'ReadyForActivation', convertedEmployeeId: converted }) }
    }
    if (url.pathname === `/api/admin/employees/${employee.id}`) return { status: 200, body: { ...employee, assignments } }
    return { status: 200, body: [] }
  })
  return paths
}

async function activate(next = () => ({ status: 200, body: ready }) as { status: number; body?: unknown }, assignments: unknown[] = []) {
  const paths = serve(next, assignments)
  const router = renderApp(`/app/candidates/${detailId}`)
  fireEvent.click(await screen.findByRole('button', { name: 'Activate worker' }))
  fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Activate worker' }))
  await screen.findByText(title)
  return { paths, router }
}
const message = () => within(screen.getByText(title).closest<HTMLElement>('[role="status"]')!)

describe('the message after an activation', () => {
  it('AC-48.9 AC-48.11 opens the employee with the next candidate, the numbers and "Assign to a site"', async () => {
    const { router } = await activate()

    expect(router.state.location.pathname).toBe(`/app/employees/${employee.id}`)
    const next = await message().findByRole('link', { name: 'Next candidate to activate (2)' })
    expect(next.getAttribute('href')).toBe(`/app/candidates/${nextId}`)
    expect(message().getByText(/Tama Rewi has waited longest/)).toBeTruthy()
    expect(message().getByText(/1 more cannot be activated/)).toBeTruthy()
    expect(message().getByRole('link', { name: 'Show ready candidates' }).getAttribute('href')).toBe('/app/candidates?status=ReadyForActivation')
    expect(message().getByRole('button', { name: 'Assign to a site' })).toBeTruthy()
  })

  it('AC-48.10 offers no assignment in the message while one is current or planned, and AC-48.11 says when nobody is left', async () => {
    await activate(() => ({ status: 200, body: { candidateId: null, fullName: null, ready: 0, visaExpired: 0 } }), [assignment])

    expect(await message().findByText('Nobody else can be activated now.')).toBeTruthy()
    expect(message().queryByRole('button', { name: 'Assign to a site' })).toBeNull()
    expect(message().queryByRole('link')).toBeNull()
  })

  it('AC-48.13 keeps the message and "Assign to a site" when the next candidate cannot be loaded', async () => {
    const { paths } = await activate(() => ({ status: 500 }))

    await waitFor(() => expect(paths).toContain('GET /api/admin/candidates/next-to-activate'))
    expect(message().getByRole('button', { name: 'Assign to a site' })).toBeTruthy()
    expect(message().queryByRole('link')).toBeNull()
  })

  it('AC-48.10 offers no assignment in the message without sites.read', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((key) => key !== 'sites.read'))
    await activate()

    await message().findByRole('link', { name: 'Next candidate to activate (2)' })
    expect(message().queryByRole('button', { name: 'Assign to a site' })).toBeNull()
  })

  it('AC-48.10 keeps the open dialog and its input when a refetch brings in an assignment', async () => {
    const assignments: unknown[] = []
    const { paths } = await activate(undefined, assignments)
    fireEvent.click(message().getByRole('button', { name: 'Assign to a site' }))
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2027-01-04' } })
    const reads = () => paths.filter((path) => path === `GET /api/admin/employees/${employee.id}`).length
    const before = reads()

    // A colleague assigned the same person; the page reads the employee again when the window gets the focus back.
    assignments.push(assignment)
    act(() => {
      focusManager.setFocused(false)
      focusManager.setFocused(true)
    })

    await waitFor(() => expect(reads()).toBeGreaterThan(before))
    await waitFor(() => expect(message().queryByRole('button', { name: 'Assign to a site', hidden: true })).toBeNull())
    expect(dialog.getByLabelText<HTMLInputElement>('Start date').value).toBe('2027-01-04')
    expect(screen.getByRole('dialog')).toBeTruthy()
    focusManager.setFocused(undefined)
  })

  it.each(['Closed', 'Active'] as const)('AC-48.13 offers no activation when the next candidate was %s meanwhile', async (status) => {
    serve(() => ({ status: 200, body: ready }))
    const reply = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((input, init) =>
      new URL((input as Request).url).pathname === `/api/admin/candidates/${nextId}`
        ? Promise.resolve(new Response(JSON.stringify(detailOf({ id: nextId, fullName: 'Tama Rewi', status })), { status: 200, headers: { 'Content-Type': 'application/json' } }))
        : reply(input, init),
    )
    const router = renderApp(`/app/candidates/${detailId}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Activate worker' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Activate worker' }))
    await screen.findByText(title)

    fireEvent.click(await message().findByRole('link', { name: 'Next candidate to activate (2)' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Tama Rewi' })).toBeTruthy()
    expect(router.state.location.pathname).toBe(`/app/candidates/${nextId}`)
    expect(screen.queryByRole('button', { name: 'Activate worker' })).toBeNull()
  })

  it('AC-48.12 keeps the message in the history entry until it is dismissed', async () => {
    const { router } = await activate()
    expect(router.state.location.state.activated).toBe(true)

    fireEvent.click(message().getByRole('button', { name: 'Dismiss' }))
    await waitFor(() => expect(screen.queryByText(title)).toBeNull())
    expect(router.state.location.state.activated).toBeUndefined()
    expect(router.state.location.pathname).toBe(`/app/employees/${employee.id}`)
  })

  it('AC-48.12 shows nothing when the employee is opened another way', async () => {
    serve(() => ({ status: 200, body: ready }))
    renderApp(`/app/employees/${employee.id}`)

    await screen.findByRole('heading', { name: employee.fullName })
    expect(screen.queryByText(title)).toBeNull()
  })

  it('AC-48.9 AC-48.10 without employees.read stays on the candidate page and offers the next candidate only', async () => {
    const keys: PermissionKey[] = permissionsOf.Admin.filter((key) => key !== 'employees.read')
    signInAs('Admin', keys)
    serve(() => ({ status: 200, body: ready }))
    const router = renderApp(`/app/candidates/${detailId}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Activate worker' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Activate worker' }))

    const person = `${detailOf().fullName} is now an active employee`
    expect(await screen.findByText(person)).toBeTruthy()
    expect(router.state.location.pathname).toBe(`/app/candidates/${detailId}`)
    expect(await screen.findByRole('link', { name: 'Next candidate to activate (2)' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Assign to a site' })).toBeNull()
  })
})
