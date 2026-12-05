import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { noor, omar, serveEmployees } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('employee list', () => {
  it('shows every column in the order the server sent, with NZ time and calendar dates', async () => {
    const api = serveEmployees([noor, omar])
    renderApp('/employees')

    const row = within(await screen.findByRole('row', { name: /Noor Khan/ }))
    expect(row.getByText('noor@example.com')).toBeTruthy()
    expect(row.getByText('Chef')).toBeTruthy()
    expect(row.getByText('Onboarding in progress').className).toContain('bg-amber-50')
    expect(row.getByText('3 Dec 2026')).toBeTruthy()
    expect(row.getByText(/^3 Dec 2026, 12:30\spm$/)).toBeTruthy()
    // An employee without a start date shows a dash.
    expect(within(screen.getByRole('row', { name: /Omar Said/ })).getByText('—')).toBeTruthy()
    const names = screen.getAllByRole('link', { name: /Khan|Said/ }).map((link) => link.textContent)
    expect(names).toEqual(['Noor Khan', 'Omar Said'])
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/employees', query: '' })
    expect(screen.queryByRole('button', { name: /new|add/i })).toBeNull()
  })

  it.each([
    ['Active', 'Active'],
    ['Offboarding in progress', 'OffboardingInProgress'],
    ['Inactive', 'Inactive'],
  ])('offers the %s filter and sends %s to the server', async (label, status) => {
    const api = serveEmployees([noor, omar])
    renderApp('/employees')
    await screen.findByText('Noor Khan')

    fireEvent.click(screen.getByRole('button', { name: label }))

    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe(`?lifecycleStatus=${status}`))
  })

  it('sends the chosen lifecycle status to the server and marks the pill pressed', async () => {
    const api = serveEmployees([noor, omar])
    renderApp('/employees')
    await screen.findByText('Noor Khan')

    fireEvent.click(screen.getByRole('button', { name: 'Onboarding in progress' }))

    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe('?lifecycleStatus=OnboardingInProgress'))
    expect(screen.getByRole('button', { name: 'Onboarding in progress' }).getAttribute('aria-pressed')).toBe('true')

    fireEvent.click(screen.getByRole('button', { name: 'All' }))
    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe(''))
  })

  it('filters by name, email or position as the user types, without a new request', async () => {
    const api = serveEmployees([noor, omar])
    renderApp('/employees')
    await screen.findByText('Noor Khan')
    const search = screen.getByRole('searchbox', { name: 'Search employees' })
    const requests = api.calls.length

    fireEvent.change(search, { target: { value: ' CLEANER ' } })
    expect(screen.getByText('Omar Said')).toBeTruthy()
    expect(screen.queryByText('Noor Khan')).toBeNull()

    fireEvent.change(search, { target: { value: 'noor@' } })
    expect(await screen.findByText('Noor Khan')).toBeTruthy()
    expect(screen.queryByText('Omar Said')).toBeNull()

    fireEvent.change(search, { target: { value: 'nothing like this' } })
    expect(screen.getByText('No employees match your search.')).toBeTruthy()
    expect(api.calls).toHaveLength(requests)
  })

  it('opens the employee on a row click and on the name link', async () => {
    serveEmployees([noor, omar])
    const router = renderApp('/employees')

    fireEvent.click(await screen.findByText('Chef'))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/employees/${noor.id}`))

    await router.navigate({ to: '/employees' })
    fireEvent.click(await screen.findByRole('link', { name: 'Omar Said' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/employees/${omar.id}`))
  })

  it('explains an empty list without a create action', async () => {
    serveEmployees([])
    renderApp('/employees')

    expect(await screen.findByText('No employees yet')).toBeTruthy()
    expect(screen.getByText('Employees appear here when you convert an approved candidate.')).toBeTruthy()
  })

  it('explains an empty filtered list', async () => {
    mockApi((_method, url) => ({ status: 200, body: url.search ? [] : [noor] }))
    renderApp('/employees')
    await screen.findByText('Noor Khan')

    fireEvent.click(screen.getByRole('button', { name: 'Onboarding in progress' }))

    expect(await screen.findByText('No employees with this status')).toBeTruthy()
  })

  it('shows a loading message until the list arrives', async () => {
    serveEmployees([noor])
    renderApp('/employees')

    expect(await screen.findByText('Loading employees…')).toBeTruthy()
    await screen.findByText('Noor Khan')
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp('/employees')

    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the employees. Reload the page to try again.')
  }, 15_000)

  it('retries a failed load and then lists the employees', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== '/api/admin/employees') return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [noor] }
    })
    renderApp('/employees')

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Noor Khan')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)

  it('links to the page from the navigation', async () => {
    serveEmployees([])
    renderApp('/employees')

    expect((await screen.findByRole('link', { name: 'Employees' })).className).toContain('text-indigo-600')
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' }).textContent).toBe('CoreSuite/Employees')
  })
})

describe('employee list sites', () => {
  const depot = { id: '11111111-1111-4111-8111-111111111111', name: 'Auckland Depot', address: '', isActive: true, createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }
  const quay = { ...depot, id: '22222222-2222-4222-8222-222222222222', name: 'Quay Kitchen' }
  const atDepot = { ...noor, activeSites: [{ siteId: depot.id, siteName: depot.name }, { siteId: quay.id, siteName: quay.name }] }
  const atQuay = { ...omar, activeSites: [{ siteId: quay.id, siteName: quay.name }] }

  it('shows the active site names, or "None" when there are none', async () => {
    serveEmployees([atDepot, { ...omar }], undefined, [depot, quay])
    renderApp('/employees')

    const row = within(await screen.findByRole('row', { name: /Noor Khan/ }))
    expect(row.getByText('Auckland Depot, Quay Kitchen')).toBeTruthy()
    expect(within(screen.getByRole('row', { name: /Omar Said/ })).getByText('None')).toBeTruthy()
  })

  it('sends the chosen site, combined with the lifecycle status, and clears it with "All sites"', async () => {
    const api = serveEmployees([atDepot, atQuay], undefined, [depot, quay])
    renderApp('/employees')
    await screen.findByText('Noor Khan')
    const filter = screen.getByRole('combobox', { name: 'Filter by site' })
    await within(filter).findByRole('option', { name: 'Quay Kitchen' })

    fireEvent.change(filter, { target: { value: quay.id } })
    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe(`?siteId=${quay.id}`))

    fireEvent.click(screen.getByRole('button', { name: 'Onboarding in progress' }))
    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe(`?lifecycleStatus=OnboardingInProgress&siteId=${quay.id}`))

    fireEvent.change(filter, { target: { value: depot.id } })
    await vi.waitFor(() => expect(screen.queryByText('Omar Said')).toBeNull())
    expect(await screen.findByText('Noor Khan')).toBeTruthy()

    fireEvent.change(filter, { target: { value: '' } })
    await vi.waitFor(() => expect(api.calls.at(-1)!.query).toBe('?lifecycleStatus=OnboardingInProgress'))
  })

  it('explains an empty result for a site', async () => {
    serveEmployees([noor], undefined, [depot])
    renderApp('/employees')
    await screen.findByText('Noor Khan')
    await within(screen.getByRole('combobox', { name: 'Filter by site' })).findByRole('option', { name: 'Auckland Depot' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by site' }), { target: { value: depot.id } })

    expect(await screen.findByText('No employees at this site')).toBeTruthy()
  })
})
