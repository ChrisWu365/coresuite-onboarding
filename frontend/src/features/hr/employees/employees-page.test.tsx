import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Employee } from '@/api/employees-list-api'
import { getAccessToken } from '@/auth/userManager'
import { employeeDetailOf, noor, omar, serveEmployees } from '@/test/employees'
import { employeePage } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const depot = { id: '11111111-1111-4111-8111-111111111111', name: 'Auckland Depot', address: '', isActive: true, createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }
const quay = { ...depot, id: '22222222-2222-4222-8222-222222222222', name: 'Quay Kitchen' }
const atDepot = { siteId: depot.id, siteName: depot.name }
const atQuay = { siteId: quay.id, siteName: quay.name }

// One employee per lifecycle status; Noor and Omar (no site) are onboarding.
const ana: Employee = { ...noor, id: 'a-1', fullName: 'Ana Active', email: 'ana@example.com', positionTitle: 'Driver', lifecycleStatus: 'Active', activeSites: [atDepot, atQuay] }
const ben: Employee = { ...noor, id: 'b-1', fullName: 'Ben Busy', email: 'ben@example.com', positionTitle: 'Cleaner', lifecycleStatus: 'Active', activeSites: [atQuay] }
const off: Employee = { ...noor, id: 'o-1', fullName: 'Olive Leaving', email: 'olive@example.com', positionTitle: 'Chef', lifecycleStatus: 'OffboardingInProgress', activeSites: [atDepot] }
const gone: Employee = { ...noor, id: 'g-1', fullName: 'Gone Away', email: 'gone@example.com', positionTitle: 'Chef', lifecycleStatus: 'Inactive', startDate: null, activeSites: [] }
const everyone = [noor, omar, ana, ben, off, gone]

/** A tab button by its label; its name also carries the count. */
const tab = (label: string) => screen.getByRole('button', { name: new RegExp(`^${label}( \\d+)?$`) })
const listed = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('link')[0]!.textContent)

describe('employee list', () => {
  it('AC-22.3 shows avatar initials, position, sites, status and the start date, in the order the server sent', async () => {
    const api = serveEmployees([noor, omar])
    renderApp('/app/employees')

    const row = within(await screen.findByRole('row', { name: /Noor Khan/ }))
    expect(row.getByText('NK')).toBeTruthy()
    expect(row.getByText('Chef')).toBeTruthy()
    expect(row.getByText('Onboarding in progress').className).toContain('bg-warning-soft')
    expect(row.getByText('3 Dec 2026')).toBeTruthy()
    // No active site: "Not assigned" in the warning colour (with the text, never colour alone).
    expect(row.getByText('Not assigned').className).toContain('text-warning')
    // An employee without a start date shows a dash.
    expect(within(screen.getByRole('row', { name: /Omar Said/ })).getByText('—')).toBeTruthy()
    expect(listed()).toEqual(['Noor Khan', 'Omar Said'])
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/employees', query: '?currentOnly=true' })
    expect(screen.queryByRole('button', { name: /new|add/i })).toBeNull()
  })

  it('AC-22.3 shows each active site as a chip', async () => {
    serveEmployees([ana, ben], undefined, [depot, quay])
    renderApp('/app/employees')

    const row = within(await screen.findByRole('row', { name: /Ana Active/ }))
    expect(row.getByText('Auckland Depot').getAttribute('data-slot')).toBe('chip')
    expect(row.getByText('Quay Kitchen').getAttribute('data-slot')).toBe('chip')
    expect(within(screen.getByRole('row', { name: /Ben Busy/ })).queryByText('Auckland Depot')).toBeNull()
  })

  it('AC-22.1 loads one page of Current, the default, and shows each tab with its count', async () => {
    const api = serveEmployees(everyone)
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')

    expect(api.calls.filter((call) => call.path === '/api/admin/employees')).toHaveLength(1)
    expect(api.calls[0]!.query).toBe('?currentOnly=true')
    expect(['Current', 'Active', 'Onboarding', 'Offboarding', 'Inactive'].map((label) => tab(label).textContent)).toEqual([
      'Current 5',
      'Active 2',
      'Onboarding 2',
      'Offboarding 1',
      'Inactive 1',
    ])
    expect(tab('Current').getAttribute('aria-pressed')).toBe('true')
    // Current holds everyone who is not Inactive.
    expect(listed()).toEqual(['Noor Khan', 'Omar Said', 'Ana Active', 'Ben Busy', 'Olive Leaving'])
  })

  it.each([
    ['Active', 'Active', ['Ana Active', 'Ben Busy']],
    ['Onboarding', 'OnboardingInProgress', ['Noor Khan', 'Omar Said']],
    ['Offboarding', 'OffboardingInProgress', ['Olive Leaving']],
    ['Inactive', 'Inactive', ['Gone Away']],
  ])('AC-22.1 the %s tab asks the server for %s and puts it in the URL', async (label, status, names) => {
    const api = serveEmployees(everyone)
    const router = renderApp('/app/employees')
    await screen.findByText('Noor Khan')

    fireEvent.click(tab(label))

    await vi.waitFor(() => expect(listed()).toEqual(names))
    expect(tab(label).getAttribute('aria-pressed')).toBe('true')
    expect(router.state.location.search).toEqual({ status })
    expect(api.lists().at(-1)).toBe(`?lifecycleStatus=${status}`)

    // Current is the default: it leaves no status in the URL.
    fireEvent.click(tab('Current'))
    await vi.waitFor(() => expect(listed()).toHaveLength(5))
    expect(router.state.location.search).toEqual({})
  })

  it('AC-22.1 opens on the tab named in the URL', async () => {
    serveEmployees(everyone)
    renderApp('/app/employees?status=Inactive')
    await screen.findByText('Gone Away')
    expect(tab('Inactive').getAttribute('aria-pressed')).toBe('true')
    expect(listed()).toEqual(['Gone Away'])
  })

  it('AC-22.1 an unknown status in the URL falls back to Current', async () => {
    serveEmployees(everyone)
    renderApp('/app/employees?status=Nonsense')
    await screen.findByText('Noor Khan')
    expect(tab('Current').getAttribute('aria-pressed')).toBe('true')
  })

  it('AC-52.4 AC-52.5 searches on the server by name, position or whole email address', async () => {
    const api = serveEmployees([noor, omar])
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')
    const search = screen.getByRole('searchbox', { name: 'Search employees' })

    fireEvent.change(search, { target: { value: ' CLEANER ' } })
    await vi.waitFor(() => expect(listed()).toEqual(['Omar Said']))
    expect(api.lists().at(-1)).toBe('?currentOnly=true&search=CLEANER')

    fireEvent.change(search, { target: { value: 'noor@example.com' } })
    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan']))

    // A part of an address finds nobody by email, and the message says what is needed.
    fireEvent.change(search, { target: { value: 'noor@' } })
    expect(await screen.findByText('No employees match your search.')).toBeTruthy()
    expect(screen.getByText('To find someone by email, enter the whole address.')).toBeTruthy()
  })

  it('opens the employee on a row click and on the name link', async () => {
    serveEmployees([noor, omar], (id) => employeeDetailOf(id === omar.id ? omar : noor))
    const router = renderApp('/app/employees')

    fireEvent.click(await screen.findByText('Chef'))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/employees/${noor.id}`))
    expect(await screen.findByRole('heading', { name: 'Noor Khan' })).toBeTruthy()

    await router.navigate({ to: '/app/employees' })
    fireEvent.click(await screen.findByRole('link', { name: 'Omar Said' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/employees/${omar.id}`))
    expect(await screen.findByRole('heading', { name: 'Omar Said' })).toBeTruthy()
  })

  it('explains an empty list without a create action', async () => {
    signInAs('Member') // AC-54.1: a member who may not import is offered nothing
    serveEmployees([])
    renderApp('/app/employees')

    expect(await screen.findByText('No employees yet')).toBeTruthy()
    expect(screen.getByText('Employees appear here when you activate a worker.')).toBeTruthy()
  })

  it('AC-22.4 explains an empty tab', async () => {
    serveEmployees([noor])
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')

    fireEvent.click(tab('Inactive'))

    expect(await screen.findByText('No employees with this status')).toBeTruthy()
  })

  it('shows a loading message until the list arrives', async () => {
    serveEmployees([noor])
    renderApp('/app/employees')

    expect(await screen.findByText('Loading employees…')).toBeTruthy()
    await screen.findByText('Noor Khan')
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp('/app/employees')

    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the employees. Reload the page to try again.')
  }, 15_000)

  it('retries a failed load and then lists the employees', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== '/api/admin/employees') return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: employeePage([noor], url) }
    })
    renderApp('/app/employees')

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Noor Khan')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)

  it('links to the page from the navigation', async () => {
    serveEmployees([])
    renderApp('/app/employees')

    expect((await screen.findByRole('link', { name: 'Employees' })).getAttribute('aria-current')).toBe('page')
    expect(screen.getByRole('heading', { level: 1, name: 'Employees' })).toBeTruthy()
  })
})
